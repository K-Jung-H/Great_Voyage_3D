using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GreatVoyage.Ocean
{
    [DefaultExecutionOrder(-200), DisallowMultipleComponent]
    public sealed class DwtWaveField : MonoBehaviour
    {
        private const int MaxContacts = 128, MaxWaves = 48;
        private const float Interval = .08f, Lifetime = 4f;
        private const int MaxTrails = 72;
        private const float TrailLife = 5f;
        private static readonly int TrailCountId = Shader.PropertyToID("_TrailCount");
        private static readonly int TrailSegmentsId = Shader.PropertyToID("_TrailSegments");
        private static readonly int TrailShapeId = Shader.PropertyToID("_TrailShape");
        private static readonly int TrailPressureId = Shader.PropertyToID("_TrailPressure");
        private static readonly int OriginId = Shader.PropertyToID("_OceanOrigin");
        private static readonly int CountId = Shader.PropertyToID("_InteractionCount");
        private static readonly int SourcesId = Shader.PropertyToID("_InteractionSources");
        private static readonly int DirectionsId = Shader.PropertyToID("_InteractionDirections");
        private static readonly int[] WaveIds = {
            Shader.PropertyToID("_Wave0"), Shader.PropertyToID("_Wave1"), Shader.PropertyToID("_Wave2"),
            Shader.PropertyToID("_Wave3"), Shader.PropertyToID("_Wave4")
        };
        [SerializeField] private ComputeShader contactShader;
        [SerializeField] private Material waveMaterial;
        [SerializeField] private DwtOceanQualityProfile qualityProfile;
        [SerializeField] private float seaLevel;
        [SerializeField] private Vector2 oceanOffset;
        public float WaveHeightScale => waveMaterial ? Mathf.Max(0, waveMaterial.GetFloat("_WaveHeightScale")) : 0;
        public float HeightGain => WaveHeightScale;
        public float MaxHeight
        {
            get
            {
                TryGetDisplacementBound(out float bound);
                return bound;
            }
        }

        public float MinHeight => -MaxHeight;

        // Material values are constant for one camera submission, including all its tiles.
        internal readonly struct DisplacementFactors
        {
            public float BaseHeight { get; }

            public float WakeScale { get; }

            public float HeightScale { get; }

            public DisplacementFactors(Material material, float heightScale)
            {
                float baseHeight = 0;
                foreach (int id in WaveIds)
                {
                    baseHeight += Mathf.Max(.01f, material.GetVector(id).x) / (2 * Mathf.PI);
                }

                float seaState = material.GetFloat("_HeightScale");
                BaseHeight = baseHeight * (Mathf.Abs(seaState) * material.GetFloat("_ProfilePeak"));
                WakeScale = material.GetFloat("_WakePeak") * Mathf.Abs(material.GetFloat("_WakeWaveStrength")) *
                    (1 + Mathf.Max(0, seaState - 1) * material.GetFloat("_WakeSeaStateResponse"));
                HeightScale = heightScale;
            }
        }

        internal DisplacementFactors GetDisplacementFactors() => new(waveMaterial, WaveHeightScale);

        public bool TryGetDisplacementBound(out float bound) => TryGetDisplacementBound(null, out bound);

        public bool TryGetDisplacementBound(Bounds? tile, out float bound)
        {
            bound = 0;
            return waveMaterial && TryGetDisplacementBound(tile, GetDisplacementFactors(), out bound);
        }

        internal bool TryGetDisplacementBound(Bounds? tile, DisplacementFactors factors, out float bound)
        {
            float interaction = 0;
            bool Overlaps(Vector2 center, float radius)
            {
                if (!tile.HasValue)
                    return true;
                var b = tile.Value;
                float dx = Mathf.Max(0, Mathf.Abs(center.x - (b.center.x + oceanOffset.x)) - b.extents.x);
                float dz = Mathf.Max(0, Mathf.Abs(center.y - (b.center.z + oceanOffset.y)) - b.extents.z);
                return dx * dx + dz * dz <= radius * radius;
            }
            for (int i = 0; i < ActiveWaves; i++)
            {
                if (Overlaps(new Vector2(sources[i].x, sources[i].y), 2.6f * sources[i].z + 1.35f))
                {
                    interaction += Mathf.Abs(sources[i].w);
                }
            }

            float wake = 0;
            for (int i = 0; i < ActiveTrailSegments; i++)
            {
                var p = trailPressures[i];
                var shape = trailShapes[i];
                float age = Mathf.Max(0, shape.z + p.w * .5f);
                float reach = Mathf.Min(80 * p.z, 3.8f * age + p.z * 6);
                if (Overlaps(new Vector2(p.x, p.y), reach))
                {
                    wake += shape.w * shape.w * Mathf.Abs(p.w);
                }
            }
            bound = (factors.BaseHeight + interaction + wake * factors.WakeScale) * factors.HeightScale;
            return float.IsFinite(bound);
        }

        private ComputeShader samplingShader;
        private double elapsed;
        private Vector2 pendingOrigin;
        private float pendingSeaLevel;
        private readonly HashSet<DwtOceanRegion> regions = new();

        internal void RegisterRegion(DwtOceanRegion region) => regions.Add(region);

        internal void UnregisterRegion(DwtOceanRegion region) => regions.Remove(region);
        internal float MaximumPatchEdge
        {
            get
            {
                float maximum = 0;
                foreach (var region in regions)
                {
                    if (region && region.isActiveAndEnabled)
                    {
                        maximum = Mathf.Max(maximum, region.MaximumPatchEdge);
                    }
                }

                return maximum;
            }
        }

        public void Configure(Material material, ComputeShader shader, float level, Vector2 offset,
            DwtOceanQualityProfile quality = null)
        {
            if (Application.isPlaying && isActiveAndEnabled)
            {
                throw new System.InvalidOperationException("Configure a Wave Field before enabling it.");
            }

            waveMaterial = material;
            contactShader = shader;
            seaLevel = level;
            oceanOffset = offset;
            qualityProfile = quality;
        }

        private bool Accepts(WaterInteractor owner) => owner && owner.isActiveAndEnabled && owner.WaveField == this;
        private struct Contact
        {
            public WaterInteractor owner;
            public int index;
            public Vector3 position, normal;
        }

        private struct PreviousContact
        {
            public Vector3 position;
            public float depth, time, nextEmission;
            public bool hasSample;
        }

        private sealed class TrailState
        {
            public Vector2 center, rear, pressureCenter;
            public float time, segmentTime, waterY;
            public Vector3 waterNormal = Vector3.up;
            public bool hasCenter, hasWakeStart;
        }

        private readonly Dictionary<WaterInteractor, TrailState> trails = new();
        private readonly Vector4[] trailHistory = new Vector4[MaxTrails], shapeHistory = new Vector4[MaxTrails];
        private readonly Vector4[] trailSegments = new Vector4[MaxTrails], trailShapes = new Vector4[MaxTrails];
        private readonly Vector4[] pressureHistory = new Vector4[MaxTrails], trailPressures = new Vector4[MaxTrails];
        private int trailHead, trailCount;
        public int ActiveTrailSegments { get; private set; }
        public Vector2 LastWakeWidths { get; private set; }

        public Material WaveMaterial => waveMaterial;
        public ComputeShader ContactShader => contactShader;
        public float SeaLevel => seaLevel;
        public Vector2 OceanOffset => oceanOffset;
        public double ElapsedSeconds => elapsed;
        public DwtOceanQualityProfile QualityProfile => qualityProfile;

        public bool TryGetWaterLevel(WaterInteractor interactor, out float waterY)
        {
            return TryGetSurfacePose(interactor, out waterY, out _);
        }

        public bool TryGetSurfacePose(WaterInteractor interactor, out float waterY, out Vector3 normal)
        {
            if (isActiveAndEnabled && Accepts(interactor) && trails.TryGetValue(interactor, out var state))
            {

                waterY = state.waterY;
                normal = state.waterNormal;
                return true;
            }
            waterY = 0;
            normal = Vector3.up;
            return false;
        }

        private readonly Contact[] pending = new Contact[MaxContacts];
        private readonly Vector2[] coordinates = new Vector2[MaxContacts];
        private readonly Vector3[] points = new Vector3[8], normals = new Vector3[8];
        private readonly Vector4[] sourceHistory = new Vector4[MaxWaves], directionHistory = new Vector4[MaxWaves];
        private readonly Vector4[] sources = new Vector4[MaxWaves], directions = new Vector4[MaxWaves];
        private readonly Dictionary<WaterInteractor, PreviousContact[]> previous = new();
        private readonly List<WaterInteractor> stale = new();

        private ComputeBuffer positions, heights;
        private AsyncGPUReadbackRequest request;
        private bool inFlight;
        private bool hasResult;
        private readonly float[] sampledHeights = new float[MaxContacts];
        private int pendingCount, waveHead, waveCount, kernel;
        private float pendingTime, nextProbe;
        public int ImpactEmissions { get; private set; }
        public int MotionEmissions { get; private set; }
        public int ActiveWaves { get; private set; }

        private void OnEnable()
        {
            var cache = GetComponent<DwtSurfaceMapCache>();
            if (cache)
            {
                cache.Invalidate();
            }

            elapsed = 0;
            if (!waveMaterial)
                return;
            if (!contactShader || !contactShader.HasKernel("SampleSurface"))
                return;
            if (!SystemInfo.supportsComputeShaders || !SystemInfo.supportsAsyncGPUReadback)
            {
                Debug.LogWarning("DWT queries require compute and async GPU readback.", this);
                return;
            }
            try
            {
                samplingShader = Instantiate(contactShader);
                samplingShader.hideFlags = HideFlags.HideAndDontSave;
                positions = new ComputeBuffer(MaxContacts, sizeof(float) * 2);
                heights = new ComputeBuffer(MaxContacts, sizeof(float));
                kernel = samplingShader.FindKernel("SampleSurface");
            }
            catch (System.Exception error)
            {
                ReleaseSampling();
                Debug.LogException(error, this);
                return;
            }
            previous.Clear();
            trails.Clear();
            trailHead = trailCount = waveHead = waveCount = 0;
            ActiveTrailSegments = ActiveWaves = 0;
            ImpactEmissions = MotionEmissions = 0;
            nextProbe = 0;
        }

        private void Update() => elapsed += GameTime.DeltaTime;

        private void LateUpdate()
        {
            if (positions == null)
                return;

            // The readback view expires even while game time is paused.
            if (inFlight && request.done)
            {
                inFlight = false;
                if (!request.hasError)
                {
                    Unity.Collections.NativeArray<float>.Copy(request.GetData<float>(), sampledHeights, pendingCount);
                    hasResult = true;
                }
            }

            if (GameTime.IsPaused(PauseTarget.WorldTime))
                return;

            if (hasResult)
            {
                hasResult = false;
                ResolveContacts(sampledHeights);
            }

            float time = (float)elapsed;
            PrepareInteractions(time);
            if (!inFlight && time >= nextProbe)
            {
                nextProbe = time + Interval;
                Probe(time);
            }
        }

        private void Probe(float time)
        {
            var offset = new Vector3(oceanOffset.x, -seaLevel, oceanOffset.y);
            pendingOrigin = oceanOffset;
            pendingSeaLevel = seaLevel;
            pendingCount = 0;
            pendingTime = time;
            stale.Clear();
            foreach (var owner in trails.Keys)
            {
                if (!Accepts(owner))
                {
                    stale.Add(owner);
                }
            }

            foreach (var owner in stale)
            {
                previous.Remove(owner);
                trails.Remove(owner);
            }
            foreach (var owner in WaterInteractor.Active)
            {
                if (!Accepts(owner))
                {
                    continue;
                }

                int count = owner.Sample(points, normals);
                if (count == 0)
                {
                    previous.Remove(owner);
                    trails.Remove(owner);
                    continue;
                }
                for (int i = 0; i < count && pendingCount < MaxContacts; i++)
                {
                    Vector3 p = points[i] + offset;
                    pending[pendingCount] = new Contact { owner = owner, index = i, position = p, normal = normals[i] };
                    coordinates[pendingCount++] = new Vector2(p.x, p.z);
                }
                if (pendingCount == MaxContacts)
                {
                    break;
                }
            }
            if (pendingCount == 0)
                return;

            Material material = waveMaterial;
            if (!material)
                return;
            Texture phase = material.GetTexture("_Exemplar");
            Texture profile = material.GetTexture("_Profile");
            if (!phase || !profile)
                return;
            WriteWaveProperties(samplingShader, phase);
            samplingShader.SetTexture(kernel, "_Exemplar", phase);
            samplingShader.SetTexture(kernel, "_Profile", profile);
            samplingShader.SetFloat("_MeshSpacing", material.GetFloat("_MeshSpacing"));
            samplingShader.SetInt("_ContactCount", pendingCount);
            positions.SetData(coordinates, 0, 0, pendingCount);
            samplingShader.SetBuffer(kernel, "_ContactPositions", positions);
            samplingShader.SetBuffer(kernel, "_ContactHeights", heights);
            samplingShader.SetFloat("_DwtMapsEnabled", 0);
            var cache = GetComponent<DwtSurfaceMapCache>();
            if (cache && cache.Prepare())
            {
                cache.BindQuery(samplingShader, kernel);
            }
            else
            {
                // The fallback still declares this texture in the compute kernel.
                samplingShader.SetTexture(kernel, "_DwtBaseMap", Texture2D.blackTexture);
            }
            samplingShader.Dispatch(kernel, (pendingCount + 31) / 32, 1, 1);
            request = AsyncGPUReadback.Request(heights, pendingCount * sizeof(float), 0);
            inFlight = true;
        }

        private void ResolveContacts(float[] data)
        {
            // The wake anchor still samples the base height for the review hull's bobbing.
            for (int first = 0; first < pendingCount;)
            {
                var owner = pending[first].owner;
                int end = first;
                float height = 0;
                while (end < pendingCount && pending[end].owner == owner)
                {
                    height += data[end++];
                }

                if (Accepts(owner))
                {
                    Vector3 normal = Vector3.up;
                    float waterY = height / (end - first);
                    if (owner.EmitsWake && owner.SampleWakeAttitude && end - first == 5)
                    {
                        Vector3 forward = pending[first + 1].position - pending[first + 2].position;
                        Vector3 right = pending[first + 3].position - pending[first + 4].position;
                        forward.y = data[first + 1] - data[first + 2];
                        right.y = data[first + 3] - data[first + 4];
                        normal = Vector3.Cross(forward, right).normalized;
                        if (normal.y < .05f)
                        {
                            normal = Vector3.up;
                        }
                    }
                    UpdateTrail(owner, waterY + pendingSeaLevel, normal, pendingOrigin);
                }
                first = end;
            }
            for (int i = 0; i < pendingCount; i++)
            {
                Contact contact = pending[i];
                if (!Accepts(contact.owner))
                {
                    continue;
                }

                if (contact.owner.EmitsWake)
                {
                    previous.Remove(contact.owner);
                    continue;
                }
                if (!previous.TryGetValue(contact.owner, out var records))
                {
                    records = new PreviousContact[8];
                    previous.Add(contact.owner, records);
                }
                ref PreviousContact last = ref records[contact.index];
                float depth = data[i] - contact.position.y;
                float dt = pendingTime - last.time;
                if (last.hasSample && dt > 0 && contact.owner.Response > 0)
                {
                    var outward = new Vector2(contact.normal.x, contact.normal.z).normalized;
                    if (last.depth < 0 && depth >= 0 && (depth - last.depth) / dt > .15f)
                    {
                        float fraction = Mathf.Clamp01(-last.depth / (depth - last.depth));
                        Emit(Vector3.Lerp(last.position, contact.position, fraction), outward,
                            Mathf.Clamp((depth - last.depth) / dt * .035f * contact.owner.Response, 0, .42f),
                            pendingTime - dt * (1 - fraction));
                        ImpactEmissions++;
                        last.nextEmission = pendingTime + .35f;
                    }
                    else if (depth >= 0 && depth < 1.2f && pendingTime >= last.nextEmission)
                    {
                        float motion = Mathf.Abs(depth - last.depth) / dt * .018f;
                        if (motion > .013f)
                        {
                            Emit(contact.position, outward, Mathf.Min(.17f, motion * contact.owner.Response), pendingTime);
                            MotionEmissions++;
                            last.nextEmission = pendingTime + .28f;
                        }
                    }
                }
                last.position = contact.position;
                last.depth = depth;
                last.time = pendingTime;
                last.hasSample = true;
            }
        }

        private void UpdateTrail(WaterInteractor owner, float waterY, Vector3 normal, Vector2 origin)
        {
            if (!trails.TryGetValue(owner, out var state))
            {
                state = new TrailState();
                trails.Add(owner, state);
            }
            state.waterY = waterY;
            state.waterNormal = normal;
            if (!owner.EmitsWake)
            {
                state.hasCenter = state.hasWakeStart = false;
                return;
            }
            Vector3 world = owner.WakeCenter;
            Vector2 center = new Vector2(world.x, world.z) + origin;
            float sampleInterval = pendingTime - state.time;
            Vector2 velocity = state.hasCenter && sampleInterval > 0 ? (center - state.center) / sampleInterval : Vector2.zero;
            state.center = center;
            state.time = pendingTime;
            state.hasCenter = true;
            float speed = velocity.magnitude;
            if (speed < .35f || owner.Response <= 0)
            {
                state.hasWakeStart = false;
                return;
            }
            Vector2 rear = center - velocity / speed * owner.WakeRearOffset;
            Vector2 pressureCenter = center;
            float left = owner.WakeWidth * .5f;
            float right = left;
            LastWakeWidths = new Vector2(left, right);
            if (!state.hasWakeStart || Vector2.Distance(state.rear, rear) > Mathf.Max(2, speed * .55f))
            {
                state.rear = rear;
                state.pressureCenter = pressureCenter;
                state.hasWakeStart = true;
                state.segmentTime = pendingTime;
                return;
            }
            float duration = pendingTime - state.segmentTime;
            if (duration < .075f || (state.rear - rear).sqrMagnitude < .0009f)
                return;
            trailHistory[trailHead] = new Vector4(state.rear.x, state.rear.y, rear.x, rear.y);
            shapeHistory[trailHead] = new Vector4(left, right, pendingTime, Mathf.Clamp01(owner.Response));
            Vector2 midpoint = (state.pressureCenter + pressureCenter) * .5f;
            // Gaussian pressure footprint and quadrature weight for this time interval.
            pressureHistory[trailHead] = new Vector4(midpoint.x, midpoint.y,
                Mathf.Clamp((left + right) * .28f, .17f, 2.5f), Mathf.Min(duration, .16f));
            trailHead = (trailHead + 1) % MaxTrails;
            trailCount = Mathf.Min(MaxTrails, trailCount + 1);
            state.rear = rear;
            state.pressureCenter = pressureCenter;
            state.segmentTime = pendingTime;
        }

        private void Emit(Vector3 p, Vector2 direction, float amplitude, float time)
        {
            if (amplitude <= 0)
                return;
            sourceHistory[waveHead] = new Vector4(p.x, p.z, time, amplitude);
            directionHistory[waveHead] = new Vector4(direction.x, direction.y, 0, 0);
            waveHead = (waveHead + 1) % MaxWaves;
            waveCount = Mathf.Min(MaxWaves, waveCount + 1);
        }

        private void PrepareInteractions(float time)
        {
            int count = 0;
            for (int i = 0; i < waveCount; i++)
            {
                int index = (waveHead - 1 - i + MaxWaves) % MaxWaves;
                Vector4 source = sourceHistory[index];
                source.z = time - source.z;
                if (source.z >= Lifetime)
                {
                    continue;
                }

                sources[count] = source;
                directions[count++] = directionHistory[index];
            }
            ActiveWaves = count;
            int trailVisible = 0;
            for (int i = 0; i < trailCount; i++)
            {
                int index = (trailHead - 1 - i + MaxTrails) % MaxTrails;
                Vector4 shape = shapeHistory[index];
                shape.z = time - shape.z;
                if (shape.z >= TrailLife)
                {
                    break;
                }

                trailSegments[trailVisible] = trailHistory[index];
                trailPressures[trailVisible] = pressureHistory[index];
                trailShapes[trailVisible++] = shape;
            }
            ActiveTrailSegments = trailVisible;
        }

        // Explicit data transfer boundary for the existing renderer and future
        // instanced Ocean regions. It does not collect contacts or dispatch queries.
        public void WriteRenderProperties(MaterialPropertyBlock target)
        {
            if (target == null)
            {
                throw new System.ArgumentNullException(nameof(target));
            }

            target.SetVector(OriginId, new Vector4(oceanOffset.x, 0, oceanOffset.y, 0));
            target.SetFloat("_OceanTime", (float)elapsed);
            WriteInteractionProperties(target, isActiveAndEnabled ? ActiveWaves : 0,
                isActiveAndEnabled ? ActiveTrailSegments : 0);
        }

        private void WriteWaveProperties(ComputeShader target, Texture exemplar)
        {
            foreach (int id in WaveIds)
            {
                target.SetVector(id, waveMaterial.GetVector(id));
            }

            target.SetVector("_Exemplar_TexelSize", new Vector4(1f / exemplar.width, 1f / exemplar.height,
                exemplar.width, exemplar.height));
            target.SetFloat("_HeightScale", waveMaterial.GetFloat("_HeightScale"));
            target.SetFloat("_WaveHeightScale", WaveHeightScale);
            target.SetFloat("_Speed", waveMaterial.GetFloat("_Speed"));
            target.SetFloat("_OceanTime", (float)elapsed);
        }

        internal void WriteSurfaceCacheProperties(ComputeShader target, Texture exemplar)
        {
            WriteWaveProperties(target, exemplar);
            target.SetFloat("_WakeWaveStrength", waveMaterial.GetFloat("_WakeWaveStrength"));
            target.SetFloat("_WakeSeaStateResponse", waveMaterial.GetFloat("_WakeSeaStateResponse"));

            int count = isActiveAndEnabled ? ActiveWaves : 0;
            int trailCount = isActiveAndEnabled ? ActiveTrailSegments : 0;
            target.SetInt(CountId, count);
            target.SetInt(TrailCountId, trailCount);
            if (count > 0)
            {
                target.SetVectorArray(SourcesId, sources);
                target.SetVectorArray(DirectionsId, directions);
            }
            if (trailCount > 0)
            {
                target.SetVectorArray(TrailSegmentsId, trailSegments);
                target.SetVectorArray(TrailShapeId, trailShapes);
                target.SetVectorArray(TrailPressureId, trailPressures);
            }
        }

        private void WriteInteractionProperties(MaterialPropertyBlock target, int count, int trailVisible)
        {
            target.SetInt(CountId, count);
            target.SetInt(TrailCountId, trailVisible);
            if (count > 0)
            {
                target.SetVectorArray(SourcesId, sources);
                target.SetVectorArray(DirectionsId, directions);
            }
            if (trailVisible > 0)
            {
                target.SetVectorArray(TrailSegmentsId, trailSegments);
                target.SetVectorArray(TrailShapeId, trailShapes);
                target.SetVectorArray(TrailPressureId, trailPressures);
            }
        }

        private void OnDisable() => ReleaseSampling();

        private void ReleaseSampling()
        {
            ActiveTrailSegments = 0;
            if (inFlight && !request.done)
            {
                request.WaitForCompletion();
            }

            inFlight = false;
            hasResult = false;
            pendingCount = 0;
            System.Array.Clear(pending, 0, pending.Length);
            stale.Clear();
            positions?.Dispose();
            heights?.Dispose();
            positions = heights = null;
            ActiveWaves = 0;
            elapsed = 0;
            LastWakeWidths = default;
            previous.Clear();
            trails.Clear();
            if (samplingShader)
            {
                if (Application.isPlaying)
                {
                    Destroy(samplingShader);
                }
                else
                {
                    DestroyImmediate(samplingShader);
                }
            }
            samplingShader = null;
        }
    }
}
