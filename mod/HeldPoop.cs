using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace InfiniteGrapple
{
    /// <summary>A poop carried in both hands, and the animation for eating it in three bites.</summary>
    internal sealed class HeldPoop : MonoBehaviour
    {
        private const int Bites = 3;
        private const float BiteSeconds = 0.95f;
        private static readonly Dictionary<Character, HeldPoop> held = new Dictionary<Character, HeldPoop>();

        public int Id;
        public bool Eating;
        private Character who;
        private Action onEaten;
        private float born, eatStarted;
        private int bitesDone;
        private Transform model;
        private ParticleSystem crumbs;

        public float Age => Time.time - born;
        public Vector3 Position => transform.position;

        public static HeldPoop On(Character who) =>
            who != null && held.TryGetValue(who, out HeldPoop poop) && poop != null ? poop : null;

        public static void Hold(Character who, int id, Action onEaten)
        {
            On(who)?.Remove();
            GameObject go = new GameObject("HeldPoop");
            HeldPoop poop = go.AddComponent<HeldPoop>();
            poop.Id = id;
            poop.who = who;
            poop.onEaten = onEaten;
            poop.born = Time.time;
            poop.model = Art.MakePoop(go.transform, id).transform;
            GameObject spray = new GameObject("Crumbs");
            spray.transform.SetParent(go.transform, false);
            poop.crumbs = Art.Spray(spray, 0.015f, 0.05f, 0.5f, 1.8f, 60f, 1f);
            held[who] = poop;
            poop.Follow();
            Art.Play(go, Art.Squelch, false);
            Smears.AddToHands(who);
        }

        public void Eat()
        {
            if (Eating) return;
            Eating = true;
            eatStarted = Time.time;
        }

        public void Remove()
        {
            if (who != null && On(who) == this) held.Remove(who);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            // Dictionary keys survive their Unity object, so clear out by value.
            Character key = null;
            foreach (KeyValuePair<Character, HeldPoop> pair in held)
                if (ReferenceEquals(pair.Value, this)) key = pair.Key;
            if (!ReferenceEquals(key, null)) held.Remove(key);
        }

        private void LateUpdate()
        {
            if (who == null || !who.gameObject.activeInHierarchy || who.data.dead) { Remove(); return; }
            Follow();
            if (!Eating) return;
            float t = (Time.time - eatStarted) / BiteSeconds;
            if (t >= bitesDone + 0.5f && bitesDone < Bites)
            {
                bitesDone++;
                crumbs.Emit(14);
                Art.Play(gameObject, Art.Squelch, false);
                Smears.AddToFace(who);
                Smears.AddToHands(who);
                model.localScale = Vector3.one * (bitesDone == Bites ? 0f : 1f - bitesDone * 0.28f);
            }
            if (t < Bites) return;
            onEaten?.Invoke();
            Remove();
        }

        private void Follow()
        {
            Vector3 left = who.GetBodypart(BodypartType.Hand_L).transform.position;
            Vector3 right = who.GetBodypart(BodypartType.Hand_R).transform.position;
            transform.SetPositionAndRotation((left + right) * 0.5f, Quaternion.LookRotation(Flat(who.data.lookDirection)));
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude < 0.001f ? Vector3.forward : v.normalized;
        }

        /// <summary>0 = held out in front, 1 = at the mouth.</summary>
        private float ToMouth()
        {
            if (!Eating) return 0f;
            float f = Mathf.Repeat((Time.time - eatStarted) / BiteSeconds, 1f);
            float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.35f, f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1f, f)));
            float chew = f > 0.35f && f < 0.75f ? Mathf.Sin((f - 0.35f) * 60f) * 0.06f : 0f;
            return lift + chew;
        }

        private Vector3 HandSpot(float side)
        {
            float m = ToMouth();
            Vector3 local = Vector3.LerpUnclamped(new Vector3(side * 0.17f, -0.45f, 0.95f), new Vector3(side * 0.13f, -0.1f, 0.6f), m);
            return who.refs.animationHeadTransform.position + who.refs.animationLookTransform.TransformDirection(local);
        }

        [HarmonyPatch(typeof(CharacterAnimations))]
        private static class HandPose
        {
            [HarmonyPostfix, HarmonyPatch("HandleIK")]
            private static void Weights(CharacterAnimations __instance)
            {
                Character c = __instance.character;
                if (On(c) == null || !c.refs.ikRight || !c.refs.ikLeft) return;
                c.refs.ikRig.weight = c.refs.ikRight.weight = c.refs.ikLeft.weight = 1f;
            }

            [HarmonyPostfix, HarmonyPatch("ConfigureIK")]
            private static void Targets(CharacterAnimations __instance)
            {
                Character c = __instance.character;
                HeldPoop poop = On(c);
                if (poop == null || !c.refs.IKHandTargetLeft || !c.refs.IKHandTargetRight) return;
                c.refs.IKHandTargetRight.position = poop.HandSpot(1f);
                c.refs.IKHandTargetLeft.position = poop.HandSpot(-1f);
                float pitch = c.data.lookValues.y;
                c.refs.IKHandTargetRight.localEulerAngles = new Vector3(-30f, -90f, -70f + pitch);
                c.refs.IKHandTargetLeft.localEulerAngles = new Vector3(-30f, 90f, 70f - pitch);
            }
        }

        // Left click eats, so keep the game from also reaching or climbing with it.
        [HarmonyPatch(typeof(CharacterInput), "Sample")]
        private static class BlockClick
        {
            private static void Postfix(CharacterInput __instance)
            {
                Character me = Character.localCharacter;
                if (me == null || me.input != __instance || On(me) == null) return;
                __instance.usePrimaryWasPressed = __instance.usePrimaryIsPressed = false;
            }
        }
    }
}
