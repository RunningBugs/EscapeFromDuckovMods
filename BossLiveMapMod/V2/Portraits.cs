using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BossLiveMapMod.V2
{
    // One local snapshot per requested species. The two candidate sprites
    // share one texture. Only copied mesh geometry is put in front of the
    // camera, never a cloned NPC, inventory, animator or AI script.
    internal sealed class Portraits : IDisposable
    {
        private sealed class Photo
        {
            internal Texture2D Pixels;
            internal Sprite Face;
            internal Sprite Body;
        }

        private const int Size = 192;
        private const int Limit = 48;
        private const int Layer = 30;
        private readonly Dictionary<Kind, Photo> ready = new Dictionary<Kind, Photo>();
        private readonly HashSet<Kind> queued = new HashSet<Kind>();
        private readonly Queue<Kind> jobs = new Queue<Kind>();
        private float next;
        public int Count => ready.Count;
        public int Pending => jobs.Count;

        public Sprite Request(Kind kind, bool head)
        {
            if (kind == null) return null;
            if (ready.TryGetValue(kind, out var photo)) return head ? photo?.Face : photo?.Body;
            if (kind.Sample?.Character != null && kind.Sample.Character.characterModel != null &&
                ready.Count + jobs.Count < Limit && queued.Add(kind)) jobs.Enqueue(kind);
            return null;
        }

        public bool Process(float now)
        {
            if (jobs.Count == 0 || now < next) return false;
            next = now + .12f;
            var kind = jobs.Dequeue();
            queued.Remove(kind);
            var actor = kind.Sample?.Character;
            if (actor == null || actor.characterModel == null) return false;
            try { ready[kind] = Capture(actor.characterModel); }
            catch (Exception ex)
            {
                ready[kind] = null;
                Debug.LogWarning("[BossLiveMapMod] Using map icon for " + kind.Key + " (" + ex.Message + ")");
            }
            return true;
        }

        private static bool VisiblePart(Transform t, Transform model)
        {
            for (; t != model && t != null; t = t.parent)
                if (!t.gameObject.activeSelf) return false;
            return true;
        }

        private static Photo Capture(CharacterModel model)
        {
            var holder = new GameObject("BLM isolated preview") { hideFlags = HideFlags.HideAndDontSave };
            var baked = new List<Mesh>();
            var before = RenderTexture.active;
            RenderTexture target = null;
            Photo photo = null;
            try
            {
                holder.transform.position = new Vector3(-1500, 8, -1500);
                var origin = model.transform;
                var scale = origin.lossyScale;
                var bounds = new Bounds();
                int parts = 0;
                var block = new MaterialPropertyBlock();
                foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer == null || !renderer.enabled || !VisiblePart(renderer.transform, origin)) continue;
                    // A point light in Duckov can be a mesh almost 30 metres
                    // wide (e.g. the red boss). Never frame or draw this volume.
                    if (renderer.name.StartsWith("SodaPointLight", StringComparison.OrdinalIgnoreCase)) continue;
                    var material = renderer.sharedMaterial;
                    if (material == null || material.shader == null || material.shader.name == "ZeroPoint") continue;
                    Mesh mesh;
                    if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh != null)
                    {
                        mesh = new Mesh();
                        baked.Add(mesh);
                        // The proxy transform applies lossyScale. Bake in renderer-local
                        // units so scaled rigs (e.g. the wolf at 44x) are scaled only once.
                        skin.BakeMesh(mesh, true);
                    }
                    else if (renderer is MeshRenderer && renderer.TryGetComponent(out MeshFilter mf)) mesh = mf.sharedMesh;
                    else continue;
                    if (mesh == null || mesh.vertexCount == 0) continue;
                    var t = renderer.transform;
                    var node = new GameObject("part") { layer = Layer, hideFlags = HideFlags.HideAndDontSave };
                    node.transform.SetParent(holder.transform, false);
                    node.transform.localPosition = origin.InverseTransformPoint(t.position);
                    node.transform.localRotation = Quaternion.Inverse(origin.rotation) * t.rotation;
                    var s = t.lossyScale;
                    node.transform.localScale = new Vector3(s.x / scale.x, s.y / scale.y, s.z / scale.z);
                    node.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var copy = node.AddComponent<MeshRenderer>();
                    var materials = renderer.sharedMaterials;
                    if (materials.Length > mesh.subMeshCount) Array.Resize(ref materials, mesh.subMeshCount);
                    copy.sharedMaterials = materials;
                    renderer.GetPropertyBlock(block);
                    if (!block.isEmpty) copy.SetPropertyBlock(block);
                    copy.receiveShadows = false;
                    copy.shadowCastingMode = ShadowCastingMode.Off;
                    if (parts++ == 0) bounds = copy.bounds;
                    else bounds.Encapsulate(copy.bounds);
                }
                if (parts == 0 || !(bounds.size.magnitude > .01f) || bounds.size.magnitude > 80f) return null;
                var obj = new GameObject("BLM snapshot camera") { hideFlags = HideFlags.HideAndDontSave };
                obj.transform.SetParent(holder.transform, false);
                var cam = obj.AddComponent<Camera>();
                cam.enabled = false;
                cam.orthographic = true;
                cam.aspect = 1;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(.016f, .035f, .055f, 0);
                cam.cullingMask = 1 << Layer;
                cam.useOcclusionCulling = false;
                cam.allowHDR = false;
                cam.allowMSAA = false;
                float radius = Mathf.Max(bounds.extents.y, bounds.extents.x * .94f + bounds.extents.z * .32f);
                cam.orthographicSize = radius * 1.07f;
                cam.transform.position = bounds.center + new Vector3(.34f, .16f, 1).normalized * (radius * 4 + 3);
                cam.transform.LookAt(bounds.center, Vector3.up);
                cam.nearClipPlane = .01f;
                cam.farClipPlane = radius * 9 + 6;
                target = RenderTexture.GetTemporary(Size, Size, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = target;
                cam.Render();
                cam.targetTexture = null;
                RenderTexture.active = target;
                photo = new Photo {
                    Pixels = new Texture2D(Size, Size, TextureFormat.RGBA32, false) {
                        name = "BLM preview", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
                    }
                };
                photo.Pixels.ReadPixels(new Rect(0, 0, Size, Size), 0, 0, false);
                // Very dark levels otherwise make thumbnail details disappear.
                // Normalize only this little preview, never world lighting or materials.
                ImproveContrast(photo.Pixels);
                photo.Pixels.Apply(false, true);
                var focus = new Vector3(.5f, .68f, 0);
                if (model.HelmatSocket != null)
                    focus = cam.WorldToViewportPoint(holder.transform.position + origin.InverseTransformPoint(model.HelmatSocket.position));
                int span = Mathf.RoundToInt(Size * .59f);
                int left = Mathf.Clamp(Mathf.RoundToInt(focus.x * Size) - span / 2, 0, Size - span);
                int bottom = Mathf.Clamp(Mathf.RoundToInt(focus.y * Size) - span / 2, 0, Size - span);
                photo.Face = Sprite.Create(photo.Pixels, new Rect(left, bottom, span, span), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect);
                photo.Body = Sprite.Create(photo.Pixels, new Rect(0, 0, Size, Size), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect);
                return photo;
            }
            catch
            {
                Destroy(photo);
                throw;
            }
            finally
            {
                holder.SetActive(false);
                RenderTexture.active = before;
                if (target != null) RenderTexture.ReleaseTemporary(target);
                foreach (var mesh in baked) Object.Destroy(mesh);
                Object.Destroy(holder);
            }
        }

        private static void ImproveContrast(Texture2D pixels)
        {
            var data = pixels.GetPixels32();
            PortraitPixels.ImproveContrast(data, pixels.width);
            pixels.SetPixels32(data);
        }

        private static void Destroy(Photo photo)
        {
            if (photo == null) return;
            if (photo.Face != null) Object.Destroy(photo.Face);
            if (photo.Body != null) Object.Destroy(photo.Body);
            if (photo.Pixels != null) Object.Destroy(photo.Pixels);
        }

        public void Dispose()
        {
            foreach (var photo in ready.Values) Destroy(photo);
            ready.Clear();
            jobs.Clear();
            queued.Clear();
        }
    }
}
