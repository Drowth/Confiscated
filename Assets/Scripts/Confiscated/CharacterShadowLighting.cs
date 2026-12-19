using System.Collections.Generic;
using UnityEngine;

namespace Confiscated
{
    /// <summary>Gives each nearby illustrated character one shadow-casting ceiling fixture.</summary>
    public sealed class CharacterShadowLighting : MonoBehaviour
    {
        readonly HashSet<Light> selected = new();
        readonly HashSet<Light> wanted = new();
        // Scanning every MeshRenderer in the school is a visible hitch, so the cutout characters are found once
        // and only re-found when something says the cast changed, or while the game is paused anyway.
        readonly List<MeshRenderer> characters = new();
        readonly Dictionary<Shader, bool> cutoutShaders = new();
        static bool dirty;
        Light[] fixtures;
        FirstPersonController player;
        float nextUpdate;
        bool scannedThisPause;

        /// <summary>Anything that creates a cutout character at runtime calls this; the next update finds it.</summary>
        public static void Invalidate() => dirty = true;

        void Awake()
        {
            var lights = new List<Light>();
            foreach (var light in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (light.type == LightType.Point && light.transform.parent != null &&
                    light.transform.parent.name == "P_CeilingLight")
                {
                    lights.Add(light);
                    if (light.shadows != LightShadows.None) selected.Add(light);
                }
            fixtures = lights.ToArray();
            dirty = true;
        }

        bool IsCutout(Material material)
        {
            if (material == null) return false;
            var shader = material.shader;
            if (shader == null) return false;
            if (!cutoutShaders.TryGetValue(shader, out bool cutout))
            {
                string name = shader.name;
                cutout = name == "Confiscated/Character Cutout" || name == "Confiscated/Chatterbox Cutout";
                cutoutShaders[shader] = cutout;
            }
            return cutout;
        }

        void Scan()
        {
            dirty = false;
            characters.Clear();
            // Inactive ones are kept too: whether each is showing is checked on every update.
            foreach (var renderer in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (IsCutout(renderer.sharedMaterial)) characters.Add(renderer);
        }

        void Update()
        {
            if (Time.unscaledTime < nextUpdate) return;
            nextUpdate = Time.unscaledTime + .3f;
            // Full game: ShadowLightBudget picks which fixtures cast. Two pickers switching the same lights on and off meant
            // extra point-light shadow maps for a frame at a time, which is what overflowed the shadow atlas.
            if (ShadowLightBudget.Running && !DemoBuild.On) return;
            // A paused game (dialogue, menus) hides the cost of one safety rescan.
            if (Time.timeScale > 0) scannedThisPause = false;
            else if (!scannedThisPause) { scannedThisPause = true; dirty = true; }
            if (dirty) Scan();
            wanted.Clear();
            var camera = Camera.main;
            Vector3 eye = camera != null ? camera.transform.position : Vector3.zero;
            foreach (var renderer in characters)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                if (!IsCutout(renderer.sharedMaterial)) continue;
                Vector3 position = renderer.transform.position;
                if (camera != null && (position - eye).sqrMagnitude > 28f * 28f) continue;
                AddNearest(position);
            }
            if (player == null) player = FindAnyObjectByType<FirstPersonController>();
            if (player != null && player.gameObject.activeInHierarchy) AddNearest(player.transform.position + Vector3.up);

            foreach (var light in selected)
                if (!wanted.Contains(light) && light != null) light.shadows = LightShadows.None;
            selected.Clear();
            foreach (var light in wanted)
            {
                if (light.shadows == LightShadows.None) light.shadows = LightShadows.Soft;
                selected.Add(light);
            }
        }

        void AddNearest(Vector3 position)
        {
            Light best = null;
            float distance = float.MaxValue;
            foreach (var light in fixtures)
            {
                if (light == null || !light.isActiveAndEnabled) continue;
                float d = (light.transform.position - position).sqrMagnitude;
                if (d >= distance || d > light.range * light.range) continue;
                best = light;
                distance = d;
            }
            if (best != null) wanted.Add(best);
        }
    }
}
