using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

namespace GreatVoyage.Ocean
{
    // The retained Renderer is a data/Zone adapter and the reversible legacy
    // fallback. No Renderer or GameObject is created for individual tiles.
    [ExecuteAlways, DisallowMultipleComponent]
    [RequireComponent(typeof(MeshRenderer), typeof(MeshFilter))]
    public sealed class DwtOceanRegion : MonoBehaviour
    {
        [SerializeField] private DwtWaveField waveField;
        [SerializeField] private Mesh tileMesh;
        [SerializeField, Min(1)] private int tilesX = 8;
        [SerializeField, Min(1)] private int tilesZ = 8;
        [SerializeField, Min(.5f)] private float tileSize = 16;
        [FormerlySerializedAs("legacyRendererEnabled"), SerializeField] private bool renderingEnabled = true;
        [SerializeField] private Shader tessellationShader;
        [SerializeField] private Mesh patchMesh;
        [SerializeField, HideInInspector] private float maximumPatchEdge = 5.656855f;
        [SerializeField, HideInInspector] private Material instancingTemplate;
        [SerializeField, HideInInspector] private Material tessellationTemplate;

        // Matrices include inverse transforms in Unity's default instancing
        // layout; 511 stays within the documented default batch capacity.
        private const int BatchCapacity = 511;
        private readonly Matrix4x4[][] batches = {
            new Matrix4x4[BatchCapacity], new Matrix4x4[BatchCapacity], new Matrix4x4[BatchCapacity]
        };
        private readonly int[] batchCounts = new int[3];
        private readonly int[] visibleCounts = new int[3];
        private readonly Bounds[] batchBounds = new Bounds[3];
        private sealed class CameraQualityState
        {
            public int columns, rows;
            public byte[] tiers;
        }

        private readonly Dictionary<Camera, CameraQualityState> cameraStates = new();
        private readonly List<Camera> staleCameras = new();
        private readonly Plane[] planes = new Plane[6];
        private MeshRenderer adapter;
        private MeshFilter filter;
        private Material sourceMaterial;
        private Shader drawShader;
        private readonly Material[] instanceMaterials = new Material[3];
        private readonly bool[] materialPrepared = new bool[3];
        private MaterialPropertyBlock properties;
        private Mesh drawMesh;
        private bool tessellating;
        private Mesh measuredMesh;
        private Bounds geometryBounds;
        private readonly List<Vector3> boundsVertices = new();
        private DwtWaveField registeredField;
        private DwtWaveField Field => waveField;
        private DwtOceanQualityProfile Quality => Field ? Field.QualityProfile : null;
        private static readonly int LodCameraId = Shader.PropertyToID("_DwtLodCamera");
        private static readonly int GeometryLodId = Shader.PropertyToID("_DwtGeometryLod");
        private static readonly int MaxTessellationId = Shader.PropertyToID("_DwtMaxTessellation");
        private static readonly int PixelRangesId = Shader.PropertyToID("_DwtPixelLodRanges");
        private static readonly int PixelEnabledId = Shader.PropertyToID("_DwtPixelLodEnabled");
        private static readonly int DebugViewId = Shader.PropertyToID("_DebugView");
        public Camera LastCamera { get; private set; }
        public int LastVisibleTiles { get; private set; }
        public int LastSubmittedBatches { get; private set; }

        public Mesh TileMesh => tileMesh;
        public DwtWaveField WaveField => Field;
        public float Width => tilesX * tileSize;
        public float Depth => tilesZ * tileSize;
        public Bounds DisplayBounds => new Bounds(transform.position, new Vector3(Width,
            Field && Field.TryGetDisplacementBound(out float height) ? height * 2 : 0, Depth));
        internal float MaximumPatchEdge => maximumPatchEdge;
        public bool TessellationActive => tessellating;
        public Mesh ActiveMesh => drawMesh;
        public int LastHighQualityTiles => visibleCounts[0];
        public int LastMediumQualityTiles => visibleCounts[1];
        public int LastFarQualityTiles => visibleCounts[2];
        public DwtOceanQualityProfile QualityProfile => Quality;
        public float LastCullHalfHeight { get; private set; }

        public bool HasValidHeightLimit => Field && Field.TryGetDisplacementBound(out _);

        private void OnValidate() => measuredMesh = null;

        public void InvalidateGeometryBounds() => measuredMesh = null;

        private void MeasureGeometryBounds()
        {
            if (measuredMesh == drawMesh)
                return;
            measuredMesh = drawMesh;
            geometryBounds = drawMesh.bounds;
            if (!drawMesh.isReadable)
                return;
            boundsVertices.Clear();
            drawMesh.GetVertices(boundsVertices);
            if (boundsVertices.Count == 0)
                return;
            geometryBounds = new Bounds(boundsVertices[0], Vector3.zero);
            foreach (var vertex in boundsVertices)
            {
                geometryBounds.Encapsulate(vertex);
            }

            boundsVertices.Clear();
        }

        public bool ValidateConfiguration(out string reason)
        {
            var field = Field;
            if (!field || !field.WaveMaterial || !Quality)
            {
                reason = "공통 Wave Field, 품질 프로필과 수면 Material을 지정하세요.";
                return false;
            }
            if (!field.isActiveAndEnabled)
            {
                reason = "공통 Wave Field가 비활성 상태입니다.";
                return false;
            }
            if (transform.lossyScale != Vector3.one || Quaternion.Angle(transform.rotation, Quaternion.identity) > .01f)
            {
                reason = "수면 영역은 회전 없이 월드 스케일 1로 배치하세요.";
                return false;
            }
            if (Mathf.Abs(transform.position.y - field.SeaLevel) > .001f)
            {
                reason = "영역의 Y를 Wave Field의 기준 수면 높이에 맞추세요.";
                return false;
            }
            if (!float.IsFinite(tileSize) || tilesX < 1 || tilesZ < 1 || tilesX > 256 || tilesZ > 256 || tileSize <= 0)
            {
                reason = "타일 수는 축마다 1~256, 타일 크기는 양수여야 합니다.";
                return false;
            }
            if (!tileMesh || tileMesh.subMeshCount != 1 || tileMesh.GetTopology(0) != MeshTopology.Triangles ||
                tileMesh.bounds.center.sqrMagnitude > .000001f ||
                Mathf.Abs(tileMesh.bounds.size.x - tileSize) > .001f || Mathf.Abs(tileMesh.bounds.size.z - tileSize) > .001f)
            {
                reason = "원점 중심이며 지정 크기와 일치하는 삼각형 TileMesh가 필요합니다.";
                return false;
            }
            reason = null;
            return true;
        }

        public void ConfigureWaveField(DwtWaveField field)
        {
            waveField = field;
            BindField();
            cameraStates.Clear();
        }

        private void BindField()
        {
            var field = isActiveAndEnabled ? Field : null;
            if (registeredField == field)
                return;
            if (registeredField)
            {
                registeredField.UnregisterRegion(this);
            }

            registeredField = field;
            if (registeredField)
            {
                registeredField.RegisterRegion(this);
            }
        }

        public bool ValidateConnection(DwtOceanRegion other, out string reason)
        {
            const float epsilon = .001f;
            if (!other || other == this || !Field || Field != other.Field || !Quality)
            {
                reason = "서로 다른 두 Ocean이 같은 Wave Field와 공통 품질 프로필을 사용해야 합니다.";
                return false;
            }
            if (transform.lossyScale != Vector3.one || other.transform.lossyScale != Vector3.one ||
                Quaternion.Angle(transform.rotation, Quaternion.identity) > .01f ||
                Quaternion.Angle(other.transform.rotation, Quaternion.identity) > .01f ||
                Mathf.Abs(transform.position.y - Field.SeaLevel) > epsilon ||
                Mathf.Abs(other.transform.position.y - Field.SeaLevel) > epsilon)
            {
                reason = "두 영역을 회전 없이 스케일 1로, 공통 수면 높이에 배치하세요.";
                return false;
            }
            if (Mathf.Abs(tileSize - other.tileSize) > epsilon)
            {
                reason = "현재 연결 방식은 두 영역의 타일 크기가 같아야 합니다.";
                return false;
            }
            var placement = GetComponentInParent<DwtOceanPlacement>();
            var otherPlacement = other.GetComponentInParent<DwtOceanPlacement>();
            if (placement != otherPlacement &&
                ((placement && placement.IsFollowing) || (otherPlacement && otherPlacement.IsFollowing)))
            {
                reason = "추종 중에도 연결을 유지하려면 같은 배치 그룹에 속해야 합니다.";
                return false;
            }
            Vector3 delta = other.transform.position - transform.position;
            int axis;
            float sign;
            if (Mathf.Abs(delta.z) < epsilon && Mathf.Abs(Depth - other.Depth) < epsilon &&
                Mathf.Abs(Mathf.Abs(delta.x) - (Width + other.Width) * .5f) < epsilon)
            {
                axis = 0;
                sign = Mathf.Sign(delta.x);
            }
            else if (Mathf.Abs(delta.x) < epsilon && Mathf.Abs(Width - other.Width) < epsilon &&
                Mathf.Abs(Mathf.Abs(delta.z) - (Depth + other.Depth) * .5f) < epsilon)
            {
                axis = 2;
                sign = Mathf.Sign(delta.z);
            }
            else
            {
                reason = "영역이 겹치거나 떨어지지 않도록 완전한 한 변을 맞대어 배치하세요.";
                return false;
            }
            // Different mesh resources may connect when their edge segmentation
            // matches. Automatic stitching of arbitrary topology is not assumed.
            bool tess = Quality.UseTessellation && SystemInfo.supportsTessellationShaders;
            if (tess && (!patchMesh || !other.patchMesh || tessellationShader != other.tessellationShader))
            {
                reason = "두 영역에 호환되는 테셀레이션 메시와 셰이더가 필요합니다.";
                return false;
            }
            Mesh first = tess ? patchMesh : tileMesh;
            Mesh second = tess ? other.patchMesh : other.tileMesh;
            if (!MatchingBorder(tileMesh, other.tileMesh, axis, sign, tileSize) ||
                !MatchingBorder(first, second, axis, sign, tileSize))
            {
                reason = "공유할 타일 경계의 정점 위치 또는 격자 구성이 다릅니다.";
                return false;
            }
            reason = "공통 수면 데이터·품질·높이와 전체 경계 격자 조건이 일치합니다. 실제 외관 확인은 별도로 필요합니다.";
            return true;
        }

        private static bool MatchingBorder(Mesh first, Mesh second, int axis, float sign, float size)
        {
            if (!first || !second || !first.isReadable || !second.isReadable ||
                first.GetTopology(0) != MeshTopology.Triangles || second.GetTopology(0) != MeshTopology.Triangles)
                return false;
            var a = Border(first, axis, sign * size * .5f);
            var b = Border(second, axis, -sign * size * .5f);
            if (a == null || b == null || a.Count != b.Count || a.Count < 2)
                return false;
            a.Sort();
            b.Sort();
            for (int i = 0; i < a.Count; i++)
            {
                if (Mathf.Abs(a[i] - b[i]) > .001f)
                    return false;
            }

            return true;
        }

        private static List<float> Border(Mesh mesh, int axis, float coordinate)
        {
            // Authoring/diagnostic path only; never called by RenderCamera.
            var result = new List<float>();
            var vertices = mesh.vertices;
            foreach (int index in mesh.GetIndices(0))
            {
                Vector3 v = vertices[index];
                if (Mathf.Abs(v[axis] - coordinate) > .001f)
                {
                    continue;
                }

                if (Mathf.Abs(v.y) > .001f)
                    return null;
                float along = v[axis == 0 ? 2 : 0];
                if (!result.Exists(value => Mathf.Abs(value - along) < .001f))
                {
                    result.Add(along);
                }
            }
            return result;
        }

        public void ConfigurePixelLod(Material fallbackTemplate, Material tessellatedTemplate)
        {
            instancingTemplate = fallbackTemplate;
            tessellationTemplate = tessellatedTemplate;
            cameraStates.Clear();
        }

        public void ConfigureTessellation(Shader shader, Mesh mesh)
        {
            // Authoring-time scan only, never per camera/frame. This keeps the
            // filter conservative when the configured subdivision cap is low.
            if (mesh)
            {
                var vertices = mesh.vertices;
                var indices = mesh.GetIndices(0);
                float maximumSquared = 0;
                for (int i = 0; i < indices.Length; i += 3)
                {
                    for (int edge = 0; edge < 3; edge++)
                    {
                        Vector3 a = vertices[indices[i + edge]];
                        Vector3 b = vertices[indices[i + (edge + 1) % 3]];
                        maximumSquared = Mathf.Max(maximumSquared, (a - b).sqrMagnitude);
                    }
                }

                maximumPatchEdge = Mathf.Sqrt(maximumSquared);
            }
            tessellationShader = shader;
            patchMesh = mesh;
        }

        private void OnEnable()
        {
            adapter = GetComponent<MeshRenderer>();
            filter = GetComponent<MeshFilter>();
            properties ??= new MaterialPropertyBlock();
            BindField();
            RenderPipelineManager.beginCameraRendering += RenderCamera;
        }

        private bool Prepare()
        {
            if (!adapter)
            {
                adapter = GetComponent<MeshRenderer>();
            }

            BindField();
            var field = Field;
            // This increment deliberately supports horizontal, unscaled regions.
            // Reject unsupported placement rather than render/query mismatches.
            if (!ValidateConfiguration(out _))
            {
                adapter.enabled = false;
                return false;
            }
            tessellating = (Quality.UseTessellation) && SystemInfo.supportsTessellationShaders &&
                tessellationShader && tessellationShader.isSupported && patchMesh &&
                patchMesh.subMeshCount == 1 && patchMesh.GetTopology(0) == MeshTopology.Triangles && patchMesh.bounds.center.sqrMagnitude < .000001f &&
                Mathf.Abs(patchMesh.bounds.size.x - tileSize) < .001f &&
                Mathf.Abs(patchMesh.bounds.size.z - tileSize) < .001f;
            drawMesh = tessellating ? patchMesh : tileMesh;
            if (!filter)
            {
                filter = GetComponent<MeshFilter>();
            }

            if (filter.sharedMesh != drawMesh)
            {
                filter.sharedMesh = drawMesh;
            }

            MeasureGeometryBounds();
            Shader selectedShader = tessellating ? tessellationShader : field.WaveMaterial.shader;
            if (sourceMaterial != field.WaveMaterial || drawShader != selectedShader)
            {
                ReleaseMaterial();
                sourceMaterial = field.WaveMaterial;
                drawShader = selectedShader;
            }
            adapter.enabled = false;
            return renderingEnabled;
        }

        private void RenderCamera(ScriptableRenderContext context, Camera camera)
        {
            using (RenderMarker.Auto())
            {
                RenderCameraCore(camera);
            }
        }

        private static readonly Unity.Profiling.ProfilerMarker RenderMarker = new("DWT.CullAndSubmit");

        private void RenderCameraCore(Camera camera)
        {
            LastCamera = camera;
            LastVisibleTiles = LastSubmittedBatches = 0;
            System.Array.Clear(batchCounts, 0, 3);
            System.Array.Clear(visibleCounts, 0, 3);
            System.Array.Clear(materialPrepared, 0, 3);
            if (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView)
                return;
            if (!Prepare())
                return;
            if (adapter.forceRenderingOff || (camera.cullingMask & (1 << gameObject.layer)) == 0)
                return;
#if UNITY_EDITOR
            if (UnityEditor.SceneVisibilityManager.instance.IsHidden(gameObject))
                return;
#endif
            properties.Clear();
            Field.WriteRenderProperties(properties);
            var cache = Field.GetComponent<DwtSurfaceMapCache>();
            if (cache && cache.Prepare())
            {
                cache.Bind(properties);
            }

            var factors = Field.GetDisplacementFactors();
            if (!Field.TryGetDisplacementBound(null, factors, out float maximum))
                return;
            LastCullHalfHeight = geometryBounds.extents.y + maximum;

            var view = camera.transform.position;
            ConfigureCameraQuality(view, out var ranges, out bool pixelLod);
            SubmitVisibleTiles(camera, view, factors, ranges, pixelLod);
        }

        private void ConfigureCameraQuality(Vector3 view, out Vector4 ranges, out bool pixelLod)
        {
            properties.SetVector(LodCameraId, new Vector4(view.x, view.y, view.z, 1));
            var quality = Quality;
            float cap = Mathf.Clamp(quality.MaxTessellation, 2, 64);
            float fine = Mathf.Max(.1f, quality.FineSpacing);
            if (tessellating)
            {
                fine = Mathf.Max(fine, Field.MaximumPatchEdge / cap);
            }

            float near = quality.NearDistance;
            float far = quality.FarDistance;
            properties.SetVector(GeometryLodId, new Vector4(Mathf.Max(0, near),
                Mathf.Max(near + 1, far), fine, Mathf.Max(fine, quality.CoarseSpacing)));
            properties.SetFloat(MaxTessellationId, cap);
            ranges = PixelRanges();
            pixelLod = quality.UsePixelLod && sourceMaterial.GetFloat(DebugViewId) < .5f;
            properties.SetVector(PixelRangesId, ranges);
            properties.SetFloat(PixelEnabledId, pixelLod ? 1 : 0);
        }

        private void SubmitVisibleTiles(Camera camera, Vector3 view, DwtWaveField.DisplacementFactors factors,
            Vector4 ranges, bool pixelLod)
        {
            Vector3 origin = transform.position;
            CameraQualityState state = QualityState(camera);
            GeometryUtility.CalculateFrustumPlanes(camera.cullingMatrix, planes);
            var render = new RenderParams(QualityMaterial(0))
            {
                camera = camera,
                layer = gameObject.layer,
                matProps = properties,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off
            };
            for (int z = 0; z < tilesZ; z++)
            {
                for (int x = 0; x < tilesX; x++)
                {
                    Vector3 center = origin + new Vector3(
                        (x - (tilesX - 1) * .5f) * tileSize, 0,
                        (z - (tilesZ - 1) * .5f) * tileSize);
                    int tile = z * tilesX + x;
                    Bounds bounds = new Bounds(center + Vector3.up * geometryBounds.center.y,
                        new Vector3(tileSize, LastCullHalfHeight * 2, tileSize));
                    if (!Field.TryGetDisplacementBound(bounds, factors, out float tileHeight))
                    {
                        continue;
                    }

                    bounds.extents = new Vector3(bounds.extents.x, geometryBounds.extents.y + tileHeight, bounds.extents.z);
                    if (!GeometryUtility.TestPlanesAABB(planes, bounds))
                    {
                        continue;
                    }
                    // Quality is measured against the base surface, not against the
                    // potentially tall wave envelope used only for visibility.
                    Bounds qualityBounds = new Bounds(center + Vector3.up * geometryBounds.center.y,
                        new Vector3(tileSize, geometryBounds.size.y, tileSize));
                    int tier = pixelLod ? SelectTier(qualityBounds.SqrDistance(view), state.tiers[tile], ranges) : 0;
                    state.tiers[tile] = (byte)tier;
                    int count = batchCounts[tier];
                    if (count == 0)
                    {
                        batchBounds[tier] = bounds;
                    }
                    else
                    {
                        batchBounds[tier].Encapsulate(bounds);
                    }

                    batches[tier][count++] = Matrix4x4.Translate(center);
                    batchCounts[tier] = count;
                    visibleCounts[tier]++;
                    LastVisibleTiles++;
                    if (count != BatchCapacity)
                    {
                        continue;
                    }

                    Submit(ref render, tier, count, batchBounds[tier]);
                    batchCounts[tier] = 0;
                }
            }

            for (int tier = 0; tier < 3; tier++)
            {
                if (batchCounts[tier] > 0)
                {
                    Submit(ref render, tier, batchCounts[tier], batchBounds[tier]);
                }
            }
        }

        private Vector4 PixelRanges()
        {
            var q = Quality;
            float start = Mathf.Max(0, q.DetailFadeStart);
            float end = Mathf.Max(start + 1, q.DetailFadeEnd);
            float effectsStart = Mathf.Max(end, q.EffectsFadeStart);
            return new Vector4(start, end, effectsStart, Mathf.Max(effectsStart + 1, q.EffectsFadeEnd));
        }

        private CameraQualityState QualityState(Camera camera)
        {
            staleCameras.Clear();
            foreach (var pair in cameraStates)
            {
                if (!pair.Key)
                {
                    staleCameras.Add(pair.Key);
                }
            }

            foreach (var stale in staleCameras)
            {
                cameraStates.Remove(stale);
            }

            if (!cameraStates.TryGetValue(camera, out var state) || state.columns != tilesX || state.rows != tilesZ)
            {
                state = new CameraQualityState { columns = tilesX, rows = tilesZ, tiers = new byte[tilesX * tilesZ] };
                cameraStates[camera] = state;
            }
            return state;
        }

        private int SelectTier(float squaredDistance, int previous, Vector4 ranges)
        {
            float distance = Mathf.Sqrt(squaredDistance);
            int tier = previous;
            var q = Quality;
            float guard = Mathf.Max(1, q.GuardDistance);
            // Upgrade immediately for correctness. Delay only downgrades;
            // keeping an expensive superset longer cannot change the image.
            while (tier > 0 && distance <= (tier == 1 ? ranges.y : ranges.w) + guard)
            {
                tier--;
            }

            while (tier < 2 && distance > (tier == 0 ? ranges.y : ranges.w) + guard + Mathf.Max(0, q.Hysteresis))
            {
                tier++;
            }

            return tier;
        }

        private Material QualityMaterial(int tier)
        {
            var material = instanceMaterials[tier];
            if (material && materialPrepared[tier])
                return material;
            if (!material)
            {
                Material template = tessellating ? tessellationTemplate : instancingTemplate;
                material = template && template.shader == drawShader ? new Material(template) : new Material(drawShader);
                material.name = sourceMaterial.name + " (Ocean tier " + tier + ")";
                material.hideFlags = HideFlags.HideAndDontSave;
                instanceMaterials[tier] = material;
            }
            material.CopyPropertiesFromMaterial(sourceMaterial);
            material.enableInstancing = true;
            material.DisableKeyword("_DWT_PIXEL_MEDIUM");
            material.DisableKeyword("_DWT_PIXEL_FAR");
            if (tier == 1)
            {
                material.EnableKeyword("_DWT_PIXEL_MEDIUM");
            }

            if (tier == 2)
            {
                material.EnableKeyword("_DWT_PIXEL_FAR");
            }

            materialPrepared[tier] = true;
            return material;
        }

        private void Submit(ref RenderParams render, int tier, int count, Bounds bounds)
        {
            render.material = QualityMaterial(tier);
            render.worldBounds = bounds;
            if (SystemInfo.supportsInstancing)
            {
                Graphics.RenderMeshInstanced(render, drawMesh, 0, batches[tier], count);
                LastSubmittedBatches++;
            }
            else
            {
                // Same visible tiles and shader data on hardware without instancing.
                for (int i = 0; i < count; i++)
                {
                    Graphics.RenderMesh(render, drawMesh, 0, batches[tier][i]);
                }

                LastSubmittedBatches += count;
            }
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= RenderCamera;
            if (registeredField)
            {
                registeredField.UnregisterRegion(this);
            }

            registeredField = null;
            if (adapter)
            {
                adapter.enabled = false;
            }

            cameraStates.Clear();
            staleCameras.Clear();
            LastCamera = null;
            LastVisibleTiles = LastSubmittedBatches = 0;
            System.Array.Clear(visibleCounts, 0, visibleCounts.Length);
            tessellating = false;
            ReleaseMaterial();
        }

        private void ReleaseMaterial()
        {
            for (int tier = 0; tier < instanceMaterials.Length; tier++)
            {
                if (!instanceMaterials[tier])
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Destroy(instanceMaterials[tier]);
                }
                else
                {
                    DestroyImmediate(instanceMaterials[tier]);
                }

                instanceMaterials[tier] = null;
            }
            sourceMaterial = null;
            drawShader = null;
        }
    }
}
