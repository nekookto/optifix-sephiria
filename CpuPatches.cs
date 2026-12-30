using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Mirror;
using Unity.Jobs.LowLevel.Unsafe;
using UnityEngine;

namespace PowerSaver
{
    /// <summary>
    /// Behaviour-preserving CPU trims. Each patch keeps the game's logic and only skips work whose
    /// result would be thrown away or would not change anything.
    /// </summary>
    internal static class CpuPatches
    {
        private const string SoloKey = "solo_network";
        private const string SettersKey = "redundant_setters";
        private const string WorkersKey = "job_workers";
        private static readonly int[] WorkerValues = { 0, 6, 4, 3, 2 };
        private static int originalWorkers = -1;
        private static ModOptions options;

        internal static bool SoloSkip;
        internal static bool SkipSetters;
        internal static long SkippedMessages;

        private static readonly AccessTools.FieldRef<Shadow, TopdownActorRenderingMetadata> ShadowActor =
            AccessTools.FieldRefAccess<Shadow, TopdownActorRenderingMetadata>("topdownActor");
        private static readonly AccessTools.FieldRef<SyncLocalPosition, Vector3> SavedScale =
            AccessTools.FieldRefAccess<SyncLocalPosition, Vector3>("savedScale");

        internal static void RegisterOptions(ModOptions settings)
        {
            settings.AddSelectionBox(WorkersKey, MenuText.Choices("game", "w6", "w4", "w3", "w2"),
                2, MenuText.Label("job_workers"), _ => ApplyWorkers());
            options = settings;
            SoloSkip = settings.GetBool(SoloKey, true);
            SkipSetters = settings.GetBool(SettersKey, true);
        }

        internal static void Install()
        {
            PowerSaverMod.Run("worker threads", () =>
            {
                originalWorkers = JobsUtility.JobWorkerCount;
                ApplyWorkers();
            });
            var harmony = PowerSaverMod.Harmony;
            PowerSaverMod.Run("solo network patch", () =>
                harmony.Patch(AccessTools.DeclaredMethod(typeof(NetworkServer), "BroadcastToConnection"),
                    transpiler: new HarmonyMethod(typeof(CpuPatches), nameof(BroadcastTranspiler))));
            PowerSaverMod.Run("shadow patch", () =>
                harmony.Patch(AccessTools.DeclaredMethod(typeof(Shadow), "LateUpdate"),
                    prefix: new HarmonyMethod(typeof(CpuPatches), nameof(ShadowLateUpdate))));
            PowerSaverMod.Run("local position patch", () =>
                harmony.Patch(AccessTools.DeclaredMethod(typeof(SyncLocalPosition), "LateUpdate"),
                    prefix: new HarmonyMethod(typeof(CpuPatches), nameof(SyncLocalPositionLateUpdate))));
        }

        // ---- Job worker threads ---------------------------------------------------------------
        // Unity starts one job worker per logical CPU minus one. The game's jobs (2D lighting, sprite
        // sorting, animation, particles) are tiny, so most of those threads only wake up, spin, and go
        // back to sleep every frame, which keeps many cores out of their low-power states.

        private static void ApplyWorkers()
        {
            if (originalWorkers < 0) return;
            int wanted = WorkerValues[Mathf.Clamp(options.GetInt(WorkersKey, 2), 0, WorkerValues.Length - 1)];
            int count = wanted <= 0 ? originalWorkers : Mathf.Min(wanted, originalWorkers);
            if (JobsUtility.JobWorkerCount == count) return;
            JobsUtility.JobWorkerCount = count;
            Debug.Log(PowerSaverMod.Tag + $"Job worker threads: {count} (game started with {originalWorkers}, max {JobsUtility.JobWorkerMaximumCount}).");
        }

        internal static void Restore()
        {
            if (originalWorkers >= 0 && JobsUtility.JobWorkerCount != originalWorkers) JobsUtility.JobWorkerCount = originalWorkers;
            originalWorkers = -1;
        }

        internal static string Summary() => $"workers {JobsUtility.JobWorkerCount}";

        // ---- Solo hosting -------------------------------------------------------------------
        // Every network tick the server serializes each observed object and sends an
        // EntityStateMessage to every ready connection. In host mode the host's own client
        // registers an empty handler for that message, so with nobody else connected the
        // message is batched, queued and dispatched for nothing. Serialization still runs as
        // normal (it clears dirty bits and keeps delta baselines for friends who join later);
        // only the send to the local connection is skipped.

        private static IEnumerable<CodeInstruction> BroadcastTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var helper = AccessTools.DeclaredMethod(typeof(CpuPatches), nameof(SendUnlessSolo));
            var list = instructions.ToList();
            int replaced = 0;
            foreach (var instruction in list)
            {
                if ((instruction.opcode == OpCodes.Callvirt || instruction.opcode == OpCodes.Call) &&
                    instruction.operand is MethodInfo method && method.Name == "Send" && method.IsGenericMethod &&
                    method.GetGenericArguments()[0] == typeof(EntityStateMessage) &&
                    typeof(NetworkConnection).IsAssignableFrom(method.DeclaringType) && method.GetParameters().Length == 2)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = helper;
                    replaced++;
                }
            }
            if (replaced != 1) throw new InvalidOperationException($"Expected one entity-state send, found {replaced}.");
            return list;
        }

        private static void SendUnlessSolo(NetworkConnection connection, EntityStateMessage message, int channelId)
        {
            if (SoloSkip && connection is LocalConnectionToClient && NetworkServer.connections.Count == 1)
            {
                SkippedMessages++;
                return;
            }
            connection.Send(message, channelId);
        }

        // ---- Redundant setters ----------------------------------------------------------------
        // Same logic as the originals, but the renderer/transform is only written when the value
        // actually changes. Writing a Transform marks the hierarchy changed and wakes renderer
        // bounds updates even when the value is identical.

        private static bool ShadowLateUpdate(Shadow __instance)
        {
            if (!SkipSetters) return true;
            var actor = ShadowActor(__instance);
            if (!actor) return false;
            var renderer = __instance.SpriteRenderer;
            Color color = renderer.color;
            float y = actor.YPos;
            float alpha;
            if (y <= 4f) alpha = __instance.defaultAlpha;
            else
            {
                alpha = (1f - (y - 4f) * 0.15f) * __instance.defaultAlpha;
                if (alpha < 0f) alpha = 0f;
            }
            if (color.a != alpha)
            {
                color.a = alpha;
                renderer.color = color;
            }
            return false;
        }

        private static bool SyncLocalPositionLateUpdate(SyncLocalPosition __instance)
        {
            if (!SkipSetters) return true;
            var target = __instance.syncTarget;
            if (!target) return false;
            var transform = __instance.transform;
            Vector3 position = target.localPosition;
            if (__instance.flipY) position.y *= -1f;
            if (!Same(transform.localPosition, position)) transform.localPosition = position;
            Vector3 scale = SavedScale(__instance);
            Vector3 targetScale = target.localScale;
            scale.x *= targetScale.x;
            scale.y *= targetScale.y;
            if (!Same(transform.localScale, scale)) transform.localScale = scale;
            return false;
        }

        // Exact comparison: Vector3 == is approximate and could skip a real (tiny) change.
        private static bool Same(Vector3 a, Vector3 b) => a.x == b.x && a.y == b.y && a.z == b.z;
    }
}
