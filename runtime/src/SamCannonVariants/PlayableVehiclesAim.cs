using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace JpT.Mods.NuclearOption.GroundUnits
{
    static class PlayableVehiclesAim
    {
        static PropertyInfo selectedStation;
        static PropertyInfo isTracking;
        static PropertyInfo stationAimPoint;
        static MethodInfo aimDelegate;
        static MethodInfo holdBarrel;
        static ManualLogSource logger;

        internal static void Install(Harmony harmony, ManualLogSource log)
        {
            var controller = AccessTools.TypeByName("PlayableVehicles.TurretController");
            if (controller == null) return;
            logger = log;
            var aimTurrets = AccessTools.Method(controller, "AimTurrets", Type.EmptyTypes);
            var gameAccess = controller.Assembly.GetType("PlayableVehicles.GameAccess");
            aimDelegate = gameAccess == null ? null : AccessTools.PropertyGetter(gameAccess, "TurretAimTurret");
            holdBarrel = AccessTools.Method(controller, "HoldBarrel", new[] { typeof(Turret), typeof(Vector3) });
            selectedStation = AccessTools.Property(controller, "SelectedStation");
            isTracking = AccessTools.Property(controller, "IsTracking");
            stationAimPoint = AccessTools.Property(controller, "StationAimPoint");
            if (aimTurrets == null || aimDelegate?.ReturnType != typeof(Action<Turret, Vector3>) ||
                holdBarrel == null || selectedStation?.PropertyType != typeof(WeaponStation) ||
                isTracking?.PropertyType != typeof(bool) || stationAimPoint?.PropertyType != typeof(Vector3))
            {
                logger.LogWarning("MADGMS traverse compatibility could not recognize this Playable Vehicles version");
                return;
            }
            try
            {
                harmony.Patch(aimTurrets, transpiler: new HarmonyMethod(typeof(PlayableVehiclesAim), nameof(RouteSharedYaw)));
            }
            catch (Exception error)
            {
                logger.LogWarning("MADGMS traverse compatibility could not patch Playable Vehicles: " + error.Message);
            }
        }

        static IEnumerable<CodeInstruction> RouteSharedYaw(IEnumerable<CodeInstruction> original)
        {
            var code = original.ToList();
            var invoke = typeof(Action<Turret, Vector3>).GetMethod(nameof(Action<Turret, Vector3>.Invoke));
            // The ordinary aiming path sends the same direction to the turret and the stabilizer.
            var matches = Enumerable.Range(0, Math.Max(0, code.Count - 7)).Where(i =>
                code[i].Calls(aimDelegate) && code[i + 1].IsLdloc() && code[i + 2].IsLdloc() &&
                code[i + 3].Calls(invoke) && code[i + 4].opcode == OpCodes.Ldarg_0 &&
                SameLoad(code[i + 1], code[i + 5]) && SameLoad(code[i + 2], code[i + 6]) &&
                code[i + 7].Calls(holdBarrel)).ToArray();
            if (matches.Length != 1 || code[matches[0]].blocks.Count != 0)
            {
                logger.LogWarning("MADGMS traverse compatibility could not identify the Playable Vehicles aiming path");
                return code;
            }
            int start = matches[0];
            var first = new CodeInstruction(OpCodes.Ldarg_0);
            code[start].MoveLabelsTo(first);
            var turret = code[start + 1];
            var direction = code[start + 2];
            code.InsertRange(start, new[]
            {
                first,
                new CodeInstruction(turret.opcode, turret.operand),
                new CodeInstruction(direction.opcode, direction.operand),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PlayableVehiclesAim), nameof(SharedYaw))),
                StoreLocal(direction)
            });
            logger.LogInfo("MADGMS shared traverse linked to Playable Vehicles cannon tracking");
            return code;
        }

        static bool SameLoad(CodeInstruction first, CodeInstruction second)
            => first.opcode == second.opcode && Equals(first.operand, second.operand);

        static CodeInstruction StoreLocal(CodeInstruction load)
        {
            if (load.opcode == OpCodes.Ldloc_0) return new CodeInstruction(OpCodes.Stloc_0);
            if (load.opcode == OpCodes.Ldloc_1) return new CodeInstruction(OpCodes.Stloc_1);
            if (load.opcode == OpCodes.Ldloc_2) return new CodeInstruction(OpCodes.Stloc_2);
            if (load.opcode == OpCodes.Ldloc_3) return new CodeInstruction(OpCodes.Stloc_3);
            return new CodeInstruction(load.opcode == OpCodes.Ldloc_S ? OpCodes.Stloc_S : OpCodes.Stloc, load.operand);
        }

        static Vector3 SharedYaw(object controller, Turret turret, Vector3 original)
        {
            if (turret.GetAttachedUnit()?.definition?.jsonKey != SamCannonVariants.AfvKey ||
                !(bool)isTracking.GetValue(controller) ||
                !(selectedStation.GetValue(controller) is WeaponStation station) ||
                station.Turrets == null)
                return original;

            foreach (var cannon in station.Turrets)
            {
                if (!cannon || cannon.transform.parent != turret.transform || !(cannon.GetWeapon() is Gun gun))
                    continue;
                var hull = turret.transform.parent;
                Vector3 originalLocal = hull.InverseTransformDirection(original);
                var aimPoint = (Vector3)stationAimPoint.GetValue(controller);
                Vector3 gunLocal = hull.InverseTransformDirection(aimPoint - gun.transform.position);
                gunLocal.y = 0f;
                if (gunLocal.sqrMagnitude < 1e-6f) return original;
                Vector3 horizontal = gunLocal.normalized * new Vector2(originalLocal.x, originalLocal.z).magnitude;
                horizontal.y = originalLocal.y;
                return hull.TransformDirection(horizontal);
            }
            return original;
        }
    }
}
