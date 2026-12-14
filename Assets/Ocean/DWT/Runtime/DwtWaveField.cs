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
        public float MaxHeight { get { TryGetDisplacementBound(out float bound); return bound; } }
        public float MinHeight => -MaxHeight;
        public bool TryGetDisplacementBound(out float bound)
            => TryGetDisplacementBound(null, out bound);
        public bool TryGetDisplacementBound(Bounds? tile, out float bound)
        {
            bound = 0;
            if (!waveMaterial) return false;
            float baseBound = 0;
            foreach (int id in WaveIds) baseBound += Mathf.Max(.01f, waveMaterial.GetVector(id).x) / (2 * Mathf.PI);
            baseBound *= Mathf.Abs(waveMaterial.GetFloat("_HeightScale")) * waveMaterial.GetFloat("_ProfilePeak");
            float interaction = 0;
            bool Overlaps(Vector2 center, float radius)
            {
                if (!tile.HasValue) return true;
                var b = tile.Value;
                float dx = Mathf.Max(0, Mathf.Abs(center.x - (b.center.x + oceanOffset.x)) - b.extents.x);
                float dz = Mathf.Max(0, Mathf.Abs(center.y - (b.center.z + oceanOffset.y)) - b.extents.z);
                return dx * dx + dz * dz <= radius * radius;
            }
            for (int i = 0; i < ActiveRenderContacts; i++)
                if (Overlaps(new Vector2(sources[i].x, sources[i].y), 2.6f * sources[i].z + 1.35f))
                    interaction += Mathf.Abs(sources[i].w);
            float wake = 0;
            for (int i = 0; i < ActiveTrailSegments; i++)
            {
                var p = trailPressures[i]; var shape = trailShapes[i];
                float age = Mathf.Max(0, shape.z + p.w * .5f);
                float reach = Mathf.Min(80 * p.z, 3.8f * age + p.z * 6);
                if (Overlaps(new Vector2(p.x, p.y), reach)) wake += shape.w * shape.w * Mathf.Abs(p.w);
            }
            wake *= waveMaterial.GetFloat("_WakePeak") * Mathf.Abs(waveMaterial.GetFloat("_WakeWaveStrength")) * (1 + Mathf.Max(0, waveMaterial.GetFloat("_HeightScale") - 1) * waveMaterial.GetFloat("_WakeSeaStateResponse"));
            bound = (baseBound + interaction + wake) * HeightGain;
            return !float.IsNaN(bound) && !float.IsInfinity(bound);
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
                    if (region && region.isActiveAndEnabled) maximum = Mathf.Max(maximum, region.MaximumPatchEdge);
                return maximum;
            }
        }

        public void Configure(Material material, ComputeShader shader, float level, Vector2 offset,
            DwtOceanQualityProfile quality = null)
        {
            if (Application.isPlaying && isActiveAndEnabled)
                throw new System.InvalidOperationException("Configure a Wave Field before enabling it.");
            waveMaterial = material; contactShader = shader; seaLevel = level; oceanOffset = offset; qualityProfile = quality;
        }

        private bool Accepts(WaterInteractor owner) => owner && owner.isActiveAndEnabled && owner.WaveField == this;
        private struct Contact
        {
            public WaterInteractor Owner;
            public int Index;
            public Vector3 Position, Normal;
        }
        private struct PreviousContact
        {
            public Vector3 Position;
            public float Depth, Time, NextEmission;
            public bool HasSample;
        }
        private sealed class TrailState
        {
            public Vector2 Center, Rear, PressureCenter;
            public float Time, SegmentTime, WaterY;
            public Vector3 WaterNormal = Vector3.up;
            public bool HasCenter, HasWakeStart;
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


                waterY = state.WaterY;
                normal = state.WaterNormal;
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
        private int pendingCount, waveHead, waveCount, kernel;
        private float pendingTime, nextProbe;
        public int ImpactEmissions { get; private set; }
        public int MotionEmissions { get; private set; }
        public int ActiveWaves { get; private set; }

        private void OnEnable()
        {
            var cache = GetComponent<DwtSurfaceMapCache>();
            if (cache) cache.Invalidate();
            elapsed = 0;
            if (!waveMaterial) return;
            if (!contactShader) return;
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
                OnDisable();
                Debug.LogException(error, this);
                return;
            }
            previous.Clear(); trails.Clear();
            trailHead = trailCount = waveHead = waveCount = 0;
            ActiveRenderContacts = ActiveTrailSegments = ActiveWaves = 0;
            ImpactEmissions = MotionEmissions = 0;
            nextProbe = 0;
        }

        private void Update() => elapsed += GameTime.DeltaTime;
        private void LateUpdate()
        {
            // Keep pending GPU results until simulation resumes; rendering reads the frozen state.
            if (GameTime.IsPaused || positions == null) return;
            float time = (float)elapsed;
            if (inFlight && request.done)
            {
                inFlight = false;
                if (!request.hasError) ResolveContacts();
            }
            Upload(time);
            if (!inFlight && time >= nextProbe)
            {
                nextProbe = time + Interval;
                Probe(time);
            }
            Upload(time);
        }

        private void Probe(float time)
        {
            Vector4 origin = new Vector4(oceanOffset.x, 0, oceanOffset.y, 0);
            pendingOrigin = oceanOffset;
            pendingSeaLevel = seaLevel;
            pendingCount = 0;
            pendingTime = time;
            stale.Clear();
            foreach (var owner in trails.Keys)
                if (!Accepts(owner)) stale.Add(owner);
            foreach (var owner in stale)
            {
                previous.Remove(owner);
                trails.Remove(owner);
            }
            foreach (var owner in WaterInteractor.Active)
            {
                if (!Accepts(owner)) continue;
                int count = owner.Sample(points, normals);
                if (count == 0) { previous.Remove(owner); trails.Remove(owner); continue; }
                for (int i = 0; i < count && pendingCount < MaxContacts; i++)
                {
                    Vector3 p = points[i] + new Vector3(origin.x, -seaLevel, origin.z);
                    pending[pendingCount] = new Contact { Owner = owner, Index = i, Position = p, Normal = normals[i] };
                    coordinates[pendingCount++] = new Vector2(p.x, p.z);
                }
                if (pendingCount == MaxContacts) break;
            }
            if (pendingCount == 0) return;

            Material material = waveMaterial;
            Texture phase = material.GetTexture("_Exemplar");
            if (!phase) return;
            foreach (int id in WaveIds) samplingShader.SetVector(id, material.GetVector(id));
            samplingShader.SetTexture(kernel, "_Exemplar", phase);
            samplingShader.SetTexture(kernel, "_Profile", material.GetTexture("_Profile"));
            samplingShader.SetVector("_Exemplar_TexelSize", new Vector4(1f / phase.width, 1f / phase.height, phase.width, phase.height));
            samplingShader.SetFloat("_HeightScale", material.GetFloat("_HeightScale"));
            samplingShader.SetFloat("_WaveHeightScale", WaveHeightScale);
            samplingShader.SetFloat("_MeshSpacing", material.GetFloat("_MeshSpacing"));
            samplingShader.SetFloat("_Speed", material.GetFloat("_Speed"));
            samplingShader.SetFloat("_OceanTime", time);
            samplingShader.SetInt("_ContactCount", pendingCount);
            positions.SetData(coordinates, 0, 0, pendingCount);
            samplingShader.SetBuffer(kernel, "_ContactPositions", positions);
            samplingShader.SetBuffer(kernel, "_ContactHeights", heights);
            samplingShader.SetFloat("_DwtMapsEnabled", 0);
            var cache = GetComponent<DwtSurfaceMapCache>();
            if (cache && cache.isActiveAndEnabled && cache.Prepare()) cache.BindQuery(samplingShader, kernel);
            samplingShader.Dispatch(kernel, (pendingCount + 31) / 32, 1, 1);
            request = AsyncGPUReadback.Request(heights, pendingCount * sizeof(float), 0);
            inFlight = true;
        }

        private void ResolveContacts()
        {
            var data = request.GetData<float>();

            // The wake anchor still samples the base height for the review hull's bobbing.
            Vector4 origin = new Vector4(pendingOrigin.x, 0, pendingOrigin.y, 0);
            for (int first = 0; first < pendingCount;)
            {
                var owner = pending[first].Owner;
                int end = first;
                float height = 0;
                while (end < pendingCount && pending[end].Owner == owner) height += data[end++];
                if (Accepts(owner))
                {
                    Vector3 normal = Vector3.up;
                    float waterY = height / (end - first);
                    if (owner.EmitsWake && owner.SampleWakeAttitude && end - first == 5)
                    {
                        Vector3 forward = pending[first + 1].Position - pending[first + 2].Position;
                        Vector3 right = pending[first + 3].Position - pending[first + 4].Position;
                        forward.y = data[first + 1] - data[first + 2];
                        right.y = data[first + 3] - data[first + 4];
                        normal = Vector3.Cross(forward, right).normalized;
                        if (normal.y < .05f) normal = Vector3.up;
                    }
                    UpdateTrail(owner, waterY + pendingSeaLevel, normal, new Vector2(origin.x, origin.z));
                }
                first = end;
            }
            for (int i = 0; i < pendingCount; i++)
            {
                Contact contact = pending[i];
                if (!Accepts(contact.Owner)) continue;
                if (contact.Owner.EmitsWake)
                {
                    previous.Remove(contact.Owner);
                    continue;
                }
                if (!previous.TryGetValue(contact.Owner, out var records))
                {
                    records = new PreviousContact[8];
                    previous.Add(contact.Owner, records);
                }
                ref PreviousContact last = ref records[contact.Index];
                float depth = data[i] - contact.Position.y;
                float dt = pendingTime - last.Time;
                if (last.HasSample && dt > 0 && contact.Owner.Response > 0)
                {
                    var outward = new Vector2(contact.Normal.x, contact.Normal.z).normalized;
                    if (last.Depth < 0 && depth >= 0 && (depth - last.Depth) / dt > .15f)
                    {
                        float fraction = Mathf.Clamp01(-last.Depth / (depth - last.Depth));
                        Emit(Vector3.Lerp(last.Position, contact.Position, fraction), outward,
                            Mathf.Clamp((depth - last.Depth) / dt * .035f * contact.Owner.Response, 0, .42f),
                            pendingTime - dt * (1 - fraction));
                        ImpactEmissions++;
                        last.NextEmission = pendingTime + .35f;
                    }
                    else if (depth >= 0 && depth < 1.2f && pendingTime >= last.NextEmission)
                    {
                        float motion = Mathf.Abs(depth - last.Depth) / dt * .018f;
                        if (motion > .013f)
                        {
                            Emit(contact.Position, outward, Mathf.Min(.17f, motion * contact.Owner.Response), pendingTime);
                            MotionEmissions++;
                            last.NextEmission = pendingTime + .28f;
                        }
                    }
                }
                last.Position = contact.Position;
                last.Depth = depth;
                last.Time = pendingTime;
                last.HasSample = true;
            }
        }

        private void UpdateTrail(WaterInteractor owner, float waterY, Vector3 normal, Vector2 origin)
        {
            if (!trails.TryGetValue(owner, out var state))
            {
                state = new TrailState();
                trails.Add(owner, state);
            }
            state.WaterY = waterY;
            state.WaterNormal = normal;
            if (!owner.EmitsWake)
            {
                state.HasCenter = state.HasWakeStart = false;
                return;
            }
            Vector3 world = owner.WakeCenter;
            Vector2 center = new Vector2(world.x, world.z) + origin;
            float elapsed = pendingTime - state.Time;
            Vector2 velocity = state.HasCenter && elapsed > 0 ? (center - state.Center) / elapsed : Vector2.zero;
            state.Center = center;
            state.Time = pendingTime;
            state.HasCenter = true;
            float speed = velocity.magnitude;
            if (speed < .35f || owner.Response <= 0)
            {
                state.HasWakeStart = false;
                return;
            }
            Vector2 rear = center - velocity / speed * owner.WakeRearOffset;
            Vector2 pressureCenter = center;
            float left = owner.WakeWidth * .5f;
            float right = left;
            LastWakeWidths = new Vector2(left, right);
            if (!state.HasWakeStart || Vector2.Distance(state.Rear, rear) > Mathf.Max(2, speed * .55f))
            {
                state.Rear = rear;
                state.PressureCenter = pressureCenter;
                state.HasWakeStart = true;
                state.SegmentTime = pendingTime;
                return;
            }
            float duration = pendingTime - state.SegmentTime;
            if (duration < .075f || (state.Rear - rear).sqrMagnitude < .0009f)
                return;
            trailHistory[trailHead] = new Vector4(state.Rear.x, state.Rear.y, rear.x, rear.y);
            shapeHistory[trailHead] = new Vector4(left, right, pendingTime, Mathf.Clamp01(owner.Response));
            Vector2 midpoint = (state.PressureCenter + pressureCenter) * .5f;
            // Gaussian pressure footprint and quadrature weight for this time interval.
            pressureHistory[trailHead] = new Vector4(midpoint.x, midpoint.y,
                Mathf.Clamp((left + right) * .28f, .17f, 2.5f), Mathf.Min(duration, .16f));
            trailHead = (trailHead + 1) % MaxTrails;
            trailCount = Mathf.Min(MaxTrails, trailCount + 1);
            state.Rear = rear;
            state.PressureCenter = pressureCenter;
            state.SegmentTime = pendingTime;
        }

        private void Emit(Vector3 p, Vector2 direction, float amplitude, float time)
        {
            if (amplitude <= 0) return;
            sourceHistory[waveHead] = new Vector4(p.x, p.z, time, amplitude);
            directionHistory[waveHead] = new Vector4(direction.x, direction.y, 0, 0);
            waveHead = (waveHead + 1) % MaxWaves;
            waveCount = Mathf.Min(MaxWaves, waveCount + 1);
        }

        private void Upload(float time)
        {
            int count = 0;
            for (int i = 0; i < waveCount; i++)
            {
                int index = (waveHead - 1 - i + MaxWaves) % MaxWaves;
                Vector4 source = sourceHistory[index];
                source.z = time - source.z;
                if (source.z >= Lifetime) continue;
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
                if (shape.z >= TrailLife) break;
                Vector4 pressure = pressureHistory[index];
                trailSegments[trailVisible] = trailHistory[index];
                trailPressures[trailVisible] = pressureHistory[index];
                trailShapes[trailVisible++] = shape;
            }
            ActiveTrailSegments = trailVisible;
            ActiveRenderContacts = count;

        }

        // Explicit data transfer boundary for the existing renderer and future
        // instanced Ocean regions. It does not collect contacts or dispatch queries.
        public void WriteRenderProperties(MaterialPropertyBlock target)
        {
            if (target == null) throw new System.ArgumentNullException(nameof(target));
            target.SetVector(OriginId, new Vector4(oceanOffset.x, 0, oceanOffset.y, 0));
            target.SetFloat("_OceanTime", (float)elapsed);
            WriteInteractionProperties(target, isActiveAndEnabled ? ActiveRenderContacts : 0,
                isActiveAndEnabled ? ActiveTrailSegments : 0);
        }
        internal void WriteSurfaceCacheProperties(ComputeShader target)
        {
            int count = isActiveAndEnabled ? ActiveRenderContacts : 0;
            int trailCount = isActiveAndEnabled ? ActiveTrailSegments : 0;
            target.SetFloat("_OceanTime", (float)elapsed);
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
        private int ActiveRenderContacts;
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

        private void OnDisable()
        {
            ActiveRenderContacts = 0;
            ActiveTrailSegments = 0;
            if (inFlight && !request.done) request.WaitForCompletion();
            inFlight = false;
            positions?.Dispose();
            heights?.Dispose();
            positions = heights = null;
            ActiveWaves = 0;
            elapsed = 0;
            previous.Clear(); trails.Clear();
            if (samplingShader)
            {
                if (Application.isPlaying) Destroy(samplingShader);
                else DestroyImmediate(samplingShader);
            }
            samplingShader = null;
        }
    }
}
