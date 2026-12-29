using System.Collections.Generic;
using GreatVoyage.Movement;
using UnityEngine;
using UnityEngine.Rendering;

namespace GreatVoyage.Grid
{
    public sealed class PlayerInteractionView : MonoBehaviour
    {
        [SerializeField] private Shader outlineShader;
        [SerializeField] private UnityEngine.UI.RawImage outline;
        [SerializeField] private UnityEngine.UI.Text prompt;
        [SerializeField] private RectTransform marker;
        private readonly List<Renderer> surfaces = new();
        private FurniturePlacement drawn;
        private Material maskMaterial;
        private Material edgeMaterial;
        private RenderTexture mask;
        private CommandBuffer commands;
        private int lastChoice = -1;
        private WorkingType lastWork;
        private bool guiding;
        private int lastSecond;
        private string lastRestriction;

        private void Awake()
        {
            maskMaterial = new Material(outlineShader);
            maskMaterial.SetFloat("_WriteMask", 1);
            edgeMaterial = new Material(outlineShader);
            outline.material = edgeMaterial;
            commands = new CommandBuffer { name = "Furniture silhouette" };
            Hide();
        }

        public void Hide()
        {
            if (!outline.enabled && !prompt.transform.parent.gameObject.activeSelf && !marker.gameObject.activeSelf)
                return;

            drawn = null;
            surfaces.Clear();
            outline.enabled = false;
            prompt.transform.parent.gameObject.SetActive(false);
            marker.gameObject.SetActive(false);
        }

        internal void Highlight(Camera camera, FurniturePlacement target)
        {
            if (!target)
            {
                Hide();
                return;
            }
            if (drawn != target || !outline.enabled)
            {
                drawn = target;
                target.GetComponentsInChildren(false, surfaces);
                outline.enabled = true;
            }
            DrawOutline(camera);
        }

        internal void Show(Camera camera, FurniturePlacement target, List<WorkingType> choices, int choice,
            Transform anchor, WorkingType work, bool crew = false, int second = 0, string restriction = null)
        {
            bool changed = drawn != target || !outline.enabled;
            if (changed)
            {
                prompt.transform.parent.gameObject.SetActive(true);
            }

            int selection = choices.Count == 0 ? -1 : choice;
            if (changed || lastChoice != selection || lastWork != work || guiding != (bool)anchor || lastSecond != second || lastRestriction != restriction)
            {
                lastSecond = second;
                lastRestriction = restriction;
                lastChoice = selection;
                lastWork = work;
                guiding = anchor;
                marker.gameObject.SetActive(guiding);
                if (selection >= 0)
                {
                    string prefix = crew ? "Crew   " : "";
                    prompt.text = restriction != null
                        ? $"<color=#A6A6A6>{prefix}{choice + 1} / {choices.Count}    {choices[choice]}    {restriction}</color>    Esc: cancel"
                        : $"<color=#FFD66A>{prefix}{choice + 1} / {choices.Count}    {choices[choice]}</color>     Arrows: choose     E: confirm     Esc: cancel";
                }
                else if (work != WorkingType.None)
                {
                    string status = guiding ? "Approaching" : $"Working {second}s";
                    prompt.text = $"<color=#FFD66A>{work}</color>     {status}     E / Esc: stop";
                }
                else
                {
                    prompt.text = "<color=#FFD66A>[ E ]</color>    Interact";
                }

                var bar = (RectTransform)prompt.transform.parent;
                bar.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, prompt.preferredWidth + 48);
            }

            if (anchor)
            {
                marker.position = camera.WorldToScreenPoint(anchor.position);
            }

            Highlight(camera, target);
        }

        private void DrawOutline(Camera camera)
        {
            int width = Mathf.Max(1, camera.pixelWidth / 2);
            int height = Mathf.Max(1, camera.pixelHeight / 2);
            if (!mask || mask.width != width || mask.height != height)
            {
                ReleaseMask();
                mask = new RenderTexture(width, height, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear)
                {
                    name = "Furniture silhouette",
                    wrapMode = TextureWrapMode.Clamp
                };
                mask.Create();
                outline.texture = mask;
                edgeMaterial.SetVector("_Pixel", new Vector4(1f / width, 1f / height, 0, 0));
            }

            commands.Clear();
            commands.SetRenderTarget(mask);
            commands.ClearRenderTarget(false, true, Color.clear);
            // The overlay samples the mask in the same screen orientation as the game camera.
            commands.SetViewProjectionMatrices(camera.worldToCameraMatrix, GL.GetGPUProjectionMatrix(camera.projectionMatrix, false));
            foreach (var surface in surfaces)
            {
                if (!surface || !surface.enabled || surface.forceRenderingOff || !surface.gameObject.activeInHierarchy)
                    continue;

                if (surface.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh)
                {
                    for (int i = 0; i < filter.sharedMesh.subMeshCount; i++)
                    {
                        commands.DrawMesh(filter.sharedMesh, surface.localToWorldMatrix, maskMaterial, i, 0);
                    }
                }
                else
                {
                    commands.DrawRenderer(surface, maskMaterial, 0, 0);
                }
            }
            Graphics.ExecuteCommandBuffer(commands);
        }

        private void ReleaseMask()
        {
            if (!mask)
                return;

            mask.Release();
            Destroy(mask);
        }

        private void OnDestroy()
        {
            commands?.Release();
            ReleaseMask();
            Destroy(maskMaterial);
            Destroy(edgeMaterial);
        }
    }
}
