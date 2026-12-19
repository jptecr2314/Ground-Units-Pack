using BepInEx;
using HarmonyLib;
using System;
using System.Reflection;
using UnityEngine;

namespace Japensou.NuclearOption.Nl98Smoke
{
    [BepInPlugin(PluginId, "NL-98 Persistent Smoke", "0.1.2.1")]
    public sealed class Nl98SmokePlugin : BaseUnityPlugin
    {
        public const string PluginId = "br.japensou.nuclearoption.nl98smoke";
        private Harmony harmony;
        private static FieldInfo motorTrails;


        private static readonly AccessTools.FieldRef<TrailEmitter, Transform> Nozzle =
            AccessTools.FieldRefAccess<TrailEmitter, Transform>("emitTransform");
        private static readonly AccessTools.FieldRef<TrailEmitter, float> NativeDelay =
            AccessTools.FieldRefAccess<TrailEmitter, float>("emitDelay");
        private static readonly AccessTools.FieldRef<TrailEmitter, float> NativeEmissionTime =
            AccessTools.FieldRefAccess<TrailEmitter, float>("emitLifetime");

        private void Awake()
        {
            harmony = new Harmony(PluginId);
            var motor = AccessTools.Inner(typeof(Missile), "Motor");
            motorTrails = AccessTools.Field(motor, "trailEmitters");
            harmony.Patch(AccessTools.Method(motor, "Activate"),
                prefix: new HarmonyMethod(typeof(Nl98SmokePlugin), nameof(BeforeMotorActivation)));
            harmony.Patch(AccessTools.Method(typeof(TrailEmitter), "FixedUpdate"),
                prefix: new HarmonyMethod(typeof(Nl98SmokePlugin), nameof(BeforeTrailUpdate)));
        }

        private static void BeforeMotorActivation(object __instance, Missile __0)
        {
            string key = __0.definition?.jsonKey;
            bool stratolance = key == "SAM_Radar2";
            if (!stratolance && key != "ARH1" && key != "JP_AFV8_NL98_MISSILE")
                return;

            foreach (var trail in (TrailEmitter[])motorTrails.GetValue(__instance))
            {
                if (!trail || trail.GetComponent<Nl98SmokeLifetime>())
                    continue;
                bool booster = trail.name == "smokeTrailBooster";
                bool mainTrail = stratolance ? trail.name == "smokeTrail" : trail.name == "smokeTrailSustainer";
                if (booster || mainTrail)
                    Configure(__0, trail, booster, stratolance);
            }
        }

        private static bool BeforeTrailUpdate(TrailEmitter __instance)
        {
            if (!__instance.TryGetComponent<Nl98SmokeLifetime>(out var effect))
                return true;
            effect.EmitAlongPath(Time.fixedDeltaTime);
            return false;
        }

        private static void Configure(Missile owner, TrailEmitter trail, bool booster, bool stratolance)
        {
            var particles = trail.GetComponent<ParticleSystem>();
            var renderer = trail.GetComponent<ParticleSystemRenderer>();
            var nozzle = Nozzle(trail);
            if (!particles || !renderer || !renderer.sharedMaterial || !nozzle)
                return;

            if (stratolance)
            {
                if (!Datum.origin)
                    return;
                // Cold Front's R9 can feed particles with native velocity into
                // the stock system. Keep the native start/stop trigger and use
                // a separate system exclusively for the persistent billows.
                var stockParticles = particles;
                var stockRenderer = renderer;
                var cloud = new GameObject("R9 persistent billows") { layer = trail.gameObject.layer };
                cloud.transform.SetParent(trail.transform, false);
                particles = cloud.AddComponent<ParticleSystem>();
                particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                var cloudSettings = particles.main;
                cloudSettings.playOnAwake = false;
                cloudSettings.simulationSpace = ParticleSystemSimulationSpace.Custom;
                cloudSettings.customSimulationSpace = Datum.origin;
                renderer = cloud.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = stockRenderer.sharedMaterial;
                renderer.shadowCastingMode = stockRenderer.shadowCastingMode;
                renderer.receiveShadows = stockRenderer.receiveShadows;

                var stockEmission = stockParticles.emission;
                stockEmission.enabled = false;
                stockParticles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                stockRenderer.enabled = false;
            }

            if (nozzle.IsChildOf(trail.transform))
            {
                var anchor = new GameObject("NL-98 smoke nozzle").transform;
                anchor.SetParent(trail.transform.parent, false);
                anchor.SetPositionAndRotation(nozzle.position, nozzle.rotation);
                Nozzle(trail) = nozzle = anchor;
            }

            float lifetime = booster ? 22f : 32f;
            var main = particles.main;
            main.startLifetime = lifetime;
            main.startSpeed = 0f;
            main.gravityModifier = 0f;
            main.maxParticles = stratolance ? 1280 : booster ? 180 : 900;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

            var emission = particles.emission;
            emission.enabled = false;
            var velocity = particles.velocityOverLifetime;
            velocity.enabled = false;
            var limit = particles.limitVelocityOverLifetime;
            limit.enabled = false;
            var inheritance = particles.inheritVelocity;
            inheritance.enabled = false;
            var noise = particles.noise;
            noise.enabled = false;
            var forces = particles.forceOverLifetime;
            forces.enabled = false;
            var externalForces = particles.externalForces;
            externalForces.enabled = false;

            var sizes = particles.sizeOverLifetime;
            sizes.enabled = true;
            sizes.separateAxes = false;
            sizes.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0, booster ? .48f : .72f),
                new Keyframe(.13f, 1f),
                new Keyframe(1f, booster ? 1.73f : 1.48f)));

            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.92f, .29f),
                    new GradientAlphaKey(.46f, .68f), new GradientAlphaKey(0f, 1f) });
            var color = particles.colorOverLifetime;
            color.enabled = true;
            color.color = fade;

            // Emitted billows use the native smoke material and its lit vertex layout.
            // The original ribbon is a different renderer and must not draw a second trail.
            var ribbons = particles.trails;
            ribbons.enabled = false;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.minParticleSize = 0f;
            renderer.maxParticleSize = .16f;
            renderer.SetActiveVertexStreams(new System.Collections.Generic.List<ParticleSystemVertexStream> {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal,
                ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.Tangent
            });
            // Reuse the native motor start/stop sequence and the floating-origin
            // simulation space. The scene owns the cloud after the missile goes away.
            trail.transform.SetParent(null, true);
            var hold = trail.gameObject.AddComponent<Nl98SmokeLifetime>();
            hold.Bind(owner, trail, nozzle, particles, lifetime, NativeDelay(trail), NativeEmissionTime(trail), booster);
            if (stratolance)
                particles.Play(false);
        }

        private void OnDestroy() => harmony?.UnpatchSelf();
    }

    public sealed class Nl98SmokeLifetime : MonoBehaviour
    {
        public Missile Owner { get; private set; }
        public ParticleSystem Particles { get; private set; }

        private TrailEmitter trail;
        private Transform nozzle;
        private System.Random variation;
        private float lifetime, delay, remaining, spacing, width;
        private float carriedDistance, nextSpacing;
        private Vector3 last;
        private bool started;

        internal void Bind(Missile owner, TrailEmitter emitter, Transform origin, ParticleSystem particles,
            float particleLifetime, float nativeDelay, float nativeEmissionTime, bool booster)
        {
            Owner = owner;
            nozzle = origin;
            trail = emitter;
            Particles = particles;
            lifetime = particleLifetime;
            delay = nativeDelay;
            remaining = nativeEmissionTime;
            spacing = booster ? 5.4f : 7.8f;
            nextSpacing = spacing;
            width = booster ? 19f : 10f;
            variation = new System.Random(emitter.GetInstanceID());
        }

        internal void EmitAlongPath(float delta)
        {
            if (!nozzle || remaining <= 0f)
            {
                trail.StopTrail();
                return;
            }
            if (delay > 0)
            {
                delay -= delta;
                return;
            }
            remaining -= delta;
            var current = nozzle.position.ToGlobalPosition().AsVector3();
            if (!started)
            {
                Emit(current);
                last = current;
                started = true;
                return;
            }
            Vector3 step = current - last;
            float distance = step.magnitude;
            if (distance < .001f)
                return;

            // A teleport or network correction should never draw a connecting line.
            if (distance > 95f)
            {
                last = current;
                carriedDistance = 0;
                return;
            }
            float offset = nextSpacing - carriedDistance;
            while (offset <= distance)
            {
                Emit(last + step * (offset / distance));
                nextSpacing = spacing * Mathf.Lerp(.72f, 1.28f, Random01());
                offset += nextSpacing;
            }
            carriedDistance = nextSpacing + distance - offset;
            last = current;
        }

        private float Random01() => (float)variation.NextDouble();

        private void Emit(Vector3 position)
        {
            var variationVector = new Vector3(Random01() - .5f, Random01() - .5f, Random01() - .5f);
            var puff = new ParticleSystem.EmitParams
            {
                position = position + variationVector * width * .14f,
                velocity = variationVector * .16f + Vector3.up * .15f,
                startSize = width * Mathf.Lerp(.81f, 1.26f, Random01()),
                startLifetime = lifetime * Mathf.Lerp(.75f, 1f, Random01()),
                rotation = Random01() * 360f,
                startColor = new Color(.89f, .9f, .91f, Mathf.Lerp(.26f, .61f, Random01())),
                randomSeed = (uint)variation.Next(1, int.MaxValue)
            };
            Particles.Emit(puff, 1);
        }
        private void LateUpdate()
        {
            if (Owner && Owner.gameObject.activeInHierarchy && !Owner.disabled)
                return;
            trail.StopTrail();
            Particles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            Destroy(gameObject, lifetime + 1f);
            enabled = false;
        }
    }
}






