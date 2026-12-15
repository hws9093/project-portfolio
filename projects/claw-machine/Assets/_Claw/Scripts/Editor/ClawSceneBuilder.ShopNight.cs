using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Claw.EditorTools
{
    public static partial class ClawSceneBuilder
    {
        const string ShopNightGenerated = Root + "/Generated_ShopNight";

        static ShopNight BuildShopNight(GameObject controls, Camera camera, Transform changer, AudioSource voice)
        {
            if (Directory.Exists(ShopNightGenerated)) AssetDatabase.DeleteAsset(ShopNightGenerated);
            Directory.CreateDirectory(ShopNightGenerated);
            AssetDatabase.Refresh();
            GhostWomanBuilder.ClearCache();
            _ghostMeshes.Clear();

            var root = Shapes.Empty(controls.transform, "매장 새벽", Vector3.zero);
            var night = controls.AddComponent<ShopNight>();
            night.presentationRoot = root;
            night.sound = Source2D(root, "새벽 효과음", false);
            night.voice = voice;
            night.changerSound = Source2D(root, "교환기 동전", false);
            night.changerSound.transform.position = changer.position + Vector3.up * 0.85f;
            night.changerSound.spatialBlend = 1f;
            night.changerSound.minDistance = 0.65f;
            night.changerSound.maxDistance = 12f;
            night.changerSound.dopplerLevel = 0f;
            night.sight = Shapes.Empty(root.transform, "보는 눈", Vector3.zero).AddComponent<SpiritSight>();
            night.sight.eye = camera;
            night.sight.ExternallyDriven = true;
            night.sight.drone = Source2D(root, "보는 눈 드론", true);
            night.sight.heartbeat = Source2D(root, "알아챔 심장", true);
            night.sight.whisper = Source2D(root, "보는 눈 속삭임", false);
            night.sight.entrySound = Source2D(root, "보는 눈 전환", false);

            var dark = ShopVolume(root, "Night", 1f, 1f);
            dark.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var nightColor = dark.Add<ColorAdjustments>();
            nightColor.saturation.Override(-26f);
            nightColor.contrast.Override(7f);
            var nightVignette = dark.Add<Vignette>();
            nightVignette.intensity.Override(0.25f);
            nightVignette.smoothness.Override(0.49f);
            var grain = dark.Add<FilmGrain>();
            grain.type.Override(FilmGrainLookup.Medium3);
            grain.intensity.Override(0.25f);

            var sightProfile = ShopVolume(root, "Sight", 5f, 0f);
            sightProfile.Add<ColorAdjustments>().postExposure.Override(0.12f);
            sightProfile.Add<ChromaticAberration>().intensity.Override(0.25f);
            night.sight.sightVolume = VolumeFor(root, "Sight");
            var pulse = ShopVolume(root, "SightEntry", 6f, 0f);
            pulse.Add<LensDistortion>().intensity.Override(-0.32f);
            night.sight.entryPulse = VolumeFor(root, "SightEntry");
            var awareness = ShopVolume(root, "Awareness", 10f, 0f);
            var vignette = awareness.Add<Vignette>();
            vignette.color.Override(new Color(0.39f, 0.015f, 0.025f));
            vignette.intensity.Override(0.58f);
            vignette.smoothness.Override(0.72f);
            awareness.Add<ChromaticAberration>().intensity.Override(0.62f);
            night.awarenessVolume = VolumeFor(root, "Awareness");
            foreach (var profile in new[] { dark, sightProfile, pulse, awareness })
            {
                foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
                EditorUtility.SetDirty(profile);
            }

            var art = Shapes.Empty(root.transform, "모델 원본", Vector3.zero);
            night.ghosts = new[]
            {
                BuildShopGhost(art.transform, root.transform, BuiltInGhosts.Maiden(), false),
                BuildShopGhost(art.transform, root.transform, BuiltInGhosts.CoinChild(), true)
            };
            var prizeArt = Shapes.Empty(art.transform, "빙의 원본", Vector3.zero);
            var (aura, _) = BuildAura(prizeArt.transform);
            night.auraTemplate = aura[0].transform.parent.gameObject;
            night.talismanTemplate = BuildTalisman(prizeArt.transform);
            art.SetActive(false);

            foreach (var tex in GhostWomanBuilder.GeneratedTextures)
                if (!AssetDatabase.Contains(tex)) AssetDatabase.CreateAsset(tex, ShopNightGenerated + "/" + tex.name + ".asset");
            foreach (var mesh in _ghostMeshes)
                if (mesh != null && !AssetDatabase.Contains(mesh)) AssetDatabase.CreateAsset(mesh, ShopNightGenerated + "/" + mesh.name + ".asset");
            _ghostMeshes.Clear();
            root.SetActive(false);
            night.enabled = false;
            return night;
        }

        static VolumeProfile ShopVolume(GameObject root, string name, float priority, float weight)
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ShopNightGenerated + "/" + name + ".asset");
            var volume = Shapes.Empty(root.transform, name, Vector3.zero).AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = priority;
            volume.weight = weight;
            volume.sharedProfile = profile;
            return profile;
        }

        static Volume VolumeFor(GameObject root, string name) => root.transform.Find(name).GetComponent<Volume>();

        static ShopGhostVisual BuildShopGhost(Transform templates, Transform root, GhostData data, bool child)
        {
            string path = Root + "/Settings/ShopGhost_" + data.id + ".asset";
            var definition = AssetDatabase.LoadAssetAtPath<GhostDef>(path);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<GhostDef>();
                definition.data = data;
                AssetDatabase.CreateAsset(definition, path);
            }

            var variant = GhostWomanVariants.Get(GhostWomanVariants.Selected);
            var fullPose = variant.ghost;
            var facePose = variant.face;
            if (child)
            {
                fullPose = new GhostWomanBuilder.Pose
                {
                    child = true, height = 1.1f, armDown = 104f, armForward = 17f,
                    headBow = 23f, headRoll = -8f, headYaw = 6f, eyes = 1
                };
                facePose = new GhostWomanBuilder.Pose
                {
                    child = true, height = 1.1f, armDown = 105f, armForward = 10f,
                    headBow = -4f, headRoll = -15f, headYaw = 4f, jawDrop = 28f, eyes = 1
                };
            }

            var full = GhostWomanBuilder.Build("Shop_" + data.id, fullPose, upperBodyOnly: false);
            var close = GhostWomanBuilder.Build("Shop_" + data.id + "_face", facePose, upperBodyOnly: true);
            var model = Shapes.Empty(templates, data.id, Vector3.zero);
            if (definition.model != null) Object.Instantiate(definition.model, model.transform);
            else GhostVisual(model.transform, full);
            var face = Shapes.Empty(root, data.id + " 얼굴", Vector3.zero);
            if (definition.presentation != null) Object.Instantiate(definition.presentation, face.transform);
            else GhostVisual(face.transform, close);
            var light = Shapes.Empty(face.transform, "얼굴 조명", close.eyeCenter + new Vector3(-0.13f, -0.13f, 0.23f)).AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 0.68f;
            light.color = child ? new Color(0.72f, 0.82f, 0.91f) : new Color(0.81f, 0.88f, 1f);
            light.intensity = child ? 0.30f : 0.7f;
            light.shadows = LightShadows.None;
            face.SetActive(false);
            return new ShopGhostVisual
            {
                definition = definition, model = model, face = face, coinSounds = child,
                eyeLocal = full.eyeCenter, faceEyeLocal = close.eyeCenter
            };
        }
    }
}
