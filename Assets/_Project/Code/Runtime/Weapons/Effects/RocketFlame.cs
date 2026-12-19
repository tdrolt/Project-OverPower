using Overpower.Abilities;
using Overpower.Arena;
using Overpower.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Weapons
{
    /// <summary>The flame behind a rocket (Marcel's guided rocket, Charlie's guided missile): puffs of the project's fire sheet in the shooter's
    /// team fire colours, left in the world as the rocket flies on. Its glow is the Arena Look's Guided Flame Glow.</summary>
    public static class RocketFlame
    {
        // Not look numbers: how long a puff lives and how densely they follow each other.
        private const float LifeSeconds = 0.22f;
        private const float PuffsPerMetre = 7f;
        public const float PuffsPerSecond = 30f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public static ParticleSystem Create(Transform parent, Vector3 localPosition, UiTheme theme, ArenaLook look, int team, float size)
        {
            var go = new GameObject("Rocket Flame");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            ParticleSystem flame = go.AddComponent<ParticleSystem>();
            flame.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = flame.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 1f;
            main.startLifetime = LifeSeconds;
            main.startSpeed = 0f;
            main.startSize = size;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.maxParticles = 96;
            main.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);

            ParticleSystem.EmissionModule emission = flame.emission;
            emission.rateOverTime = PuffsPerSecond;
            emission.rateOverDistance = PuffsPerMetre;

            ParticleSystem.ShapeModule shape = flame.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.04f;

            FlameLook.FireColours colours = FlameLook.Colours(theme, FlameLook.Edge(theme, -1), team);
            ParticleSystem.ColorOverLifetimeModule colour = flame.colorOverLifetime;
            colour.enabled = true;
            colour.color = new ParticleSystem.MinMaxGradient(colours.Core);

            ParticleSystem.SizeOverLifetimeModule shrink = flame.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.25f));

            ParticleSystem.TextureSheetAnimationModule sheet = flame.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = FlameLook.FireSheetTiles;
            sheet.numTilesY = FlameLook.FireSheetTiles;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.timeMode = ParticleSystemAnimationTimeMode.FPS;
            sheet.fps = Mathf.Max(1f, look.flameFlickerFps);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = FlameLook.SheetMaterial(look, true, colours.TeamSheets);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            float glow = look.guidedFlameGlow;
            block.SetVector(BaseColorId, new Vector4(glow, glow, glow, 1f));
            renderer.SetPropertyBlock(block);

            flame.Play(true);
            return flame;
        }

        /// <summary>The last puffs burn out where the rocket ended instead of vanishing with it.</summary>
        public static void LeaveBehind(ParticleSystem flame)
        {
            flame.transform.SetParent(null, true);
            flame.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Object.Destroy(flame.gameObject, LifeSeconds + 0.05f);
        }
    }
}
