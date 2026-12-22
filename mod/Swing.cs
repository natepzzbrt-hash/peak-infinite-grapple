using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace InfiniteGrapple
{
    /// <summary>
    /// Rope-swing and rocket physics for the local player. While active it replaces the game's own
    /// gravity, air drag and walking force, which would otherwise kill a swing within a second.
    /// </summary>
    internal static class Swing
    {
        public static Transform Anchor;
        public static Vector3 AnchorLocal;
        public static float RopeLength, PullAt;
        public static bool Hooked;      // Rope attached.
        public static bool Flinging;    // Let go in mid-air, still carrying momentum.
        public static bool Rocketing;
        public static float RocketStarted;
        public static bool FallProtected;

        private static readonly BodypartType[] Limbs = { BodypartType.Hand_L, BodypartType.Hand_R, BodypartType.Foot_L, BodypartType.Foot_R };
        private static bool flying;
        private static float flingStarted;

        public static Vector3 AnchorPoint => Anchor.TransformPoint(AnchorLocal);

        public static void Hook(Character me, RaycastHit hit, float travel)
        {
            Anchor = hit.transform;
            AnchorLocal = Anchor.InverseTransformPoint(hit.point);
            RopeLength = Vector3.Distance(me.Center, hit.point) + 0.5f;
            PullAt = Time.time + travel;
            Hooked = true;
        }

        public static void Unhook()
        {
            Hooked = false;
            Anchor = null;
            Flinging = flying;
            flingStarted = Time.time;
        }

        public static void Stop()
        {
            Hooked = Flinging = Rocketing = flying = false;
            Anchor = null;
        }

        private static void Step(Character me, float gameDrag)
        {
            CharacterData data = me.data;
            float dt = Time.fixedDeltaTime;
            bool roped = Hooked && Anchor != null && Time.time >= PullAt;
            bool reeling = roped && me.input.jumpIsPressed;

            if (Flinging && ((data.isGrounded && Time.time - flingStarted > 0.2f) || data.isClimbingAnything || data.isInWater))
                Flinging = false;

            bool walking = data.isGrounded && !reeling && !Rocketing;
            flying = Rocketing || ((roped || Flinging) && !walking);
            if (!flying)
            {
                // Rope pays out freely while you walk around, then goes tight when you step off an edge.
                if (roped) RopeLength = Mathf.Max(RopeLength, Vector3.Distance(me.Center, AnchorPoint));
                return;
            }

            if (Rocketing || reeling) data.sinceJump = 0f; // Stops the game from planting our feet.
            if (Plugin.NoFallDamage.Value || !Flinging) data.sinceGrounded = 0.35f;

            List<Bodypart> parts = me.refs.ragdoll.partList;
            Vector3 average = Vector3.zero;
            int count = 0;
            foreach (Bodypart part in parts)
            {
                if (part.Rig.isKinematic) continue;
                average += part.Rig.linearVelocity;
                count++;
            }
            if (count == 0) return;
            average /= count;

            float control = data.currentRagdollControll;
            Vector3 v = average / Mathf.Max(0.5f, Mathf.Lerp(1f, gameDrag, control)); // Undo the game's drag.

            if (Rocketing)
            {
                float t = Time.time - RocketStarted;
                Vector3 wobble = new Vector3(Mathf.Sin(t * 2.3f) + Mathf.Sin(t * 5.1f), 0f, Mathf.Cos(t * 1.9f) - Mathf.Sin(t * 4.3f)) * 4f;
                v = Vector3.MoveTowards(v, Vector3.up * Plugin.RocketSpeed.Value + wobble, 90f * dt);
                // Tumble and flail.
                Vector3 spin = new Vector3(Mathf.Sin(t * 3.1f), Mathf.Sin(t * 1.7f), Mathf.Cos(t * 2.7f)) * 260f;
                me.GetBodypartRig(BodypartType.Torso).AddTorque(spin, ForceMode.Acceleration);
                me.GetBodypartRig(BodypartType.Hip).AddTorque(spin, ForceMode.Acceleration);
                for (int i = 0; i < Limbs.Length; i++)
                    me.GetBodypartRig(Limbs[i]).AddForce(new Vector3(Mathf.Sin(t * 9f + i * 2f), Mathf.Sin(t * 11f + i), Mathf.Cos(t * 8f + i * 3f)) * 110f, ForceMode.Acceleration);
            }
            else
            {
                v += Vector3.down * Plugin.Gravity.Value * dt;
                if (control >= 0.9f) v += Vector3.ClampMagnitude(data.worldMovementInput, 1f) * Plugin.SwingControl.Value * dt;
                v *= 1f - 0.04f * dt;
                if (roped) v = ApplyRope(me, v, reeling, dt);
            }
            // The game turns Unity's own gravity on for limp ragdolls; don't count it twice.
            if (control < 0.9f) v -= Physics.gravity * dt;
            v = Vector3.ClampMagnitude(v, Plugin.MaxSpeed.Value);

            // The same change on every limb moves the whole body without stretching the ragdoll.
            Vector3 change = v - average;
            foreach (Bodypart part in parts)
                if (!part.Rig.isKinematic) part.Rig.linearVelocity += change;
            Item item = data.currentItem;
            if (item != null && item.rig != null && !item.rig.isKinematic) item.rig.linearVelocity += change;
        }

        private static Vector3 ApplyRope(Character me, Vector3 v, bool reeling, float dt)
        {
            Vector3 fromHook = me.Center - AnchorPoint;
            float distance = fromHook.magnitude;
            if (distance < 0.01f) return v;
            Vector3 outward = fromHook / distance;

            if (reeling) RopeLength = Mathf.Max(Plugin.StopDistance.Value, Mathf.Min(RopeLength, distance + 0.5f) - Plugin.ReelSpeed.Value * dt);
            else if (me.input.crouchIsPressed) RopeLength += 12f * dt;

            // A rope only pulls, never pushes: act only once it is stretched tight.
            float stretch = distance - RopeLength;
            if (stretch > 0f)
            {
                float inward = -Mathf.Min(stretch * 8f, Mathf.Max(10f, Plugin.ReelSpeed.Value));
                float radial = Vector3.Dot(v, outward);
                if (radial > inward) v += outward * (inward - radial);
                // Hang from the arm holding the rope.
                me.GetBodypart(BodypartType.Hand_R).AddForce(-outward * 120f, ForceMode.Acceleration);
            }
            return v;
        }

        [HarmonyPatch(typeof(CharacterMovement))]
        private static class MovementPatches
        {
            private static bool Mine(CharacterMovement m) => flying && m.character != null && m.character.IsLocal;

            [HarmonyPostfix, HarmonyPatch("FixedUpdate")]
            private static void AfterMove(CharacterMovement __instance)
            {
                if ((Hooked || Flinging || Rocketing) && __instance.character != null && __instance.character.IsLocal)
                    Step(__instance.character, __instance.drag);
                else if (__instance.character != null && __instance.character.IsLocal) flying = false;
            }

            [HarmonyPrefix, HarmonyPatch("GetGravityForce")]
            private static bool Gravity(CharacterMovement __instance, ref Vector3 __result)
            {
                if (!Mine(__instance)) return true;
                __result = Vector3.zero;
                return false;
            }

            [HarmonyPrefix, HarmonyPatch("GetMovementForce")]
            private static bool Walk(CharacterMovement __instance, ref float __result)
            {
                if (!Mine(__instance)) return true;
                __result = 0f;
                return false;
            }

            [HarmonyPrefix, HarmonyPatch("CheckFallDamage")]
            private static bool FallDamage(CharacterMovement __instance) =>
                !(FallProtected && __instance.character != null && __instance.character.IsLocal);
        }
    }
}
