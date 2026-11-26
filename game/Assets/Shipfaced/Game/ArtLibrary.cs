using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Shipfaced.Game
{
    // The models made in Blender (tools/art.ps1), loaded by name from Resources/Models. A model never replaces a body:
    // it hangs under the grey-box object as a child called "Model", and the caller switches the primitive's renderer off.
    // Root name, scale, collider and rigidbody stay as they were, so physics, prop ids and network sync do not change.
    // A palette model wears the one Palette material; whatever material the import gave it is dropped. A textured model (the
    // tavern's shell and bar, painted textures) is attached with ownMaterials and keeps the materials glTFast imported.
    // Started with -greybox, or with a model missing, nothing is loaded and the primitives show as before.
    public static class ArtLibrary
    {
        static bool? greybox;
        static Material palette, paletteUnlit;
        static readonly Dictionary<string, GameObject> sources = new Dictionary<string, GameObject>();

        public static bool Greybox
        {
            get
            {
                greybox ??= Array.IndexOf(Environment.GetCommandLineArgs(), "-greybox") >= 0;
                return greybox.Value;
            }
        }

        public static Material Palette => palette != null ? palette : palette = Resources.Load<Material>("Mats/Palette");

        // The same palette with no lighting: for things too far away to be lit by the scene (clouds).
        public static Material PaletteUnlit => paletteUnlit != null ? paletteUnlit : paletteUnlit = Resources.Load<Material>("Mats/PaletteUnlit");

        public static bool Has(string model) => Source(model) != null;

        static GameObject Source(string model)
        {
            if (Greybox || string.IsNullOrEmpty(model)) return null;
            if (!sources.TryGetValue(model, out GameObject source))
                sources[model] = source = Resources.Load<GameObject>("Models/" + model);
            return source;
        }

        // The model as a child of parent, at parent's origin and facing its forward. With realSize (the default) it is
        // drawn at the size it was modelled, whatever scale parent has; without, it takes parent's scale. Null when
        // there is no such model (or -greybox), and then nothing is changed. distant: unlit, and no part in shadows.
        // ownMaterials: the model keeps the materials it was imported with; shadows on, colliders removed, as for the rest.
        public static Transform Attach(string model, Transform parent, bool realSize = true, bool distant = false, bool ownMaterials = false)
        {
            GameObject source = Source(model);
            if (source == null) return null;
            Transform t = UnityEngine.Object.Instantiate(source).transform;
            t.name = "Model";
            t.SetParent(parent, false);
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            Vector3 s = parent.lossyScale;
            t.localScale = realSize ? new Vector3(1f / s.x, 1f / s.y, 1f / s.z) : Vector3.one;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (!ownMaterials) r.sharedMaterial = distant ? PaletteUnlit : Palette;
                r.shadowCastingMode = distant ? ShadowCastingMode.Off : ShadowCastingMode.On;
                r.receiveShadows = !distant;
            }
            // Bodies and grab rays belong to the grey-box object alone.
            foreach (var c in t.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.Destroy(c);
            return t;
        }

        // The part of a model with this name, at any depth; null if there is none.
        public static Transform Part(Transform model, string name)
        {
            if (model == null) return null;
            if (model.name == name) return model;
            for (int i = 0; i < model.childCount; i++)
            {
                Transform found = Part(model.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
