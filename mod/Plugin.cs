using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using ExitGames.Client.Photon;
using HarmonyLib;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace InfiniteGrapple
{
    [BepInPlugin(Id, "Infinite Grapple", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "infinitegrapple.peak";
        public const string Version = "1.0.0";

        internal static ManualLogSource Log;
        internal static Plugin Instance;
        internal static ConfigEntry<bool> NoFallDamage;
        internal static ConfigEntry<float> ReelSpeed, StopDistance, Gravity, SwingControl, MaxSpeed, RocketSpeed, Volume;
        private ConfigEntry<KeyCode> grappleKey, poopKey, eatKey;
        private ConfigEntry<float> maxRange, hungerRestored, rocketCharge, rocketSeconds;
        private ConfigEntry<bool> showHint;

        // Photon event used only to show ropes, poop and smears to other players who have the mod.
        // The base game ignores event codes it doesn't know.
        private const byte VisualEvent = 173;
        private const string EventTag = "InfiniteGrapple/1";
        private enum Visual : byte { RopeOff, RopeOn, Poop, PickUp, Eat, Drop, RocketOn, RocketOff }

        private readonly Dictionary<int, RopeVisual> ropes = new Dictionary<int, RopeVisual>();
        private readonly Dictionary<int, RocketVisual> rockets = new Dictionary<int, RocketVisual>();
        private readonly List<int> deadRopes = new List<int>();

        private Character owner; // Who the current swing or rocket belongs to.
        private float hookedAt, busyUntil, pushStarted, lastPoop = -10f;
        private bool pushing, hintDismissed;
        private int nextPoopId;
        private GUIStyle hintStyle;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            grappleKey = Config.Bind("Controls", "GrappleKey", KeyCode.F, "Press to hook, press again to let go. Mouse3/Mouse4 are the side mouse buttons.");
            poopKey = Config.Bind("Controls", "PoopKey", KeyCode.P, "Tap to poop. Hold to set off the diarrhea rocket. Tap while carrying a poop to drop it.");
            eatKey = Config.Bind("Controls", "EatKey", KeyCode.Mouse0, "Eat the poop you're carrying.");
            showHint = Config.Bind("Controls", "ShowHints", true, "Show key hints on screen.");

            maxRange = Config.Bind("Grapple", "MaxRange", 0f, "0 = infinite. Any other number limits the range.");
            ReelSpeed = Bind("Grapple", "ReelSpeed", 24f, 5f, 60f, "How fast holding jump reels you in.");
            StopDistance = Bind("Grapple", "StopDistance", 2f, 1f, 10f, "Shortest the rope gets.");
            Gravity = Bind("Grapple", "SwingGravity", 20f, 5f, 40f, "Gravity while swinging. Higher makes faster, heavier swings.");
            SwingControl = Bind("Grapple", "SwingControl", 9f, 0f, 40f, "How hard WASD pushes you in the air.");
            MaxSpeed = Bind("Grapple", "MaxSpeed", 45f, 10f, 100f, "Top speed.");
            NoFallDamage = Config.Bind("Grapple", "NoFallDamage", true, "No fall damage from swinging or rocketing until you land.");

            hungerRestored = Bind("Poop", "HungerRestored", 0.1f, 0.025f, 1f, "How much hunger one poop removes. 1 is the whole bar.");
            rocketCharge = Bind("Poop", "RocketChargeSeconds", 2f, 0.5f, 10f, "How long to hold before the rocket goes off.");
            RocketSpeed = Bind("Poop", "RocketSpeed", 26f, 5f, 80f, "How fast the rocket goes up.");
            rocketSeconds = Bind("Poop", "RocketSeconds", 5f, 1f, 60f, "How long the rocket lasts. You can't stop it early.");
            Volume = Bind("Poop", "Volume", 0.6f, 0f, 1f, "Loudness of the poop sounds. 0 is silent.");

            new Harmony(Id).PatchAll(typeof(Plugin).Assembly);
            Log.LogInfo($"Infinite Grapple {Version} loaded. {grappleKey.Value} = grapple, {poopKey.Value} = poop.");
        }

        private ConfigEntry<float> Bind(string section, string key, float value, float min, float max, string about) =>
            Config.Bind(section, key, value, new ConfigDescription(about, new AcceptableValueRange<float>(min, max)));

        // Photon isn't ready as early as Awake.
        private void Start() => PhotonNetwork.NetworkingClient.EventReceived += OnPhotonEvent;

        private void OnDestroy()
        {
            if (PhotonNetwork.NetworkingClient != null)
                PhotonNetwork.NetworkingClient.EventReceived -= OnPhotonEvent;
        }

        private static bool Able(Character c) =>
            c != null && c.data != null && c.data.fullyConscious && !c.data.dead &&
            c.data.carrier == null && !c.warping && !c.IsStuck();

        private static bool TakesInput(Character c) => GUIManager.instance != null && c.CanDoInput();

        private void Update()
        {
            Character me = Character.localCharacter;
            if (me == null)
            {
                Swing.Stop();
                Swing.FallProtected = pushing = false;
                owner = null;
                return;
            }
            UpdateGrapple(me);
            UpdatePooping(me);
            UpdateHeldPoop(me);

            bool active = Swing.Hooked || Swing.Flinging || Swing.Rocketing;
            if (active) busyUntil = Time.time + 0.3f;
            else if (Swing.FallProtected && Time.time > busyUntil && (me.data.isGrounded || me.data.isClimbingAnything))
                Swing.FallProtected = false;
        }

        // ---- Grapple ----

        private void UpdateGrapple(Character me)
        {
            bool pressed = UnityInput.Current.GetKeyDown(grappleKey.Value) && TakesInput(me);
            if (Swing.Hooked)
            {
                bool climbed = me.data.isClimbingAnything && Time.time - hookedAt > 0.25f;
                bool lost = me != owner || Swing.Anchor == null || !Swing.Anchor.gameObject.activeInHierarchy;
                if (pressed || climbed || lost || !Able(me)) Unhook();
            }
            else if (pressed && Able(me) && !Swing.Rocketing) TryHook(me);
        }

        private void TryHook(Character me)
        {
            if (MainCamera.instance == null || MainCamera.instance.cam == null) return;
            Transform cam = MainCamera.instance.cam.transform;
            float range = maxRange.Value > 0f ? maxRange.Value : Mathf.Infinity;
            if (!Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, range,
                    HelperFunctions.terrainMapMask, QueryTriggerInteraction.Ignore)) return;
            if (hit.distance < 2.5f) return; // Too close to swing from, usually the ground at your feet.

            DropHeld(me);
            me.refs.climbing.StopAnyClimbing();
            owner = me;
            hookedAt = Time.time;
            hintDismissed = true;
            Swing.FallProtected = NoFallDamage.Value;
            Swing.Hook(me, hit, RopeVisual.TravelTime(hit.distance));
            ShowRope(me, hit.point);
            Send(me, Visual.RopeOn, 0, hit.point, Vector3.zero);
        }

        private void Unhook()
        {
            Swing.Unhook();
            if (owner == null) return;
            HideRope(owner.photonView.ViewID);
            Send(owner, Visual.RopeOff, 0, Vector3.zero, Vector3.zero);
        }

        // ---- Poop ----

        private void UpdatePooping(Character me)
        {
            if (Swing.Rocketing)
            {
                // No way out: it runs until it runs out.
                if (!Able(me) || Time.time - Swing.RocketStarted > rocketSeconds.Value) StopRocket(me);
                return;
            }
            bool held = UnityInput.Current.GetKey(poopKey.Value);
            if (!pushing)
            {
                if (!UnityInput.Current.GetKeyDown(poopKey.Value) || !Able(me) || !TakesInput(me)) return;
                pushing = true;
                pushStarted = Time.time;
            }
            else if (!Able(me)) pushing = false;
            else if (!held)
            {
                pushing = false;
                if (HeldPoop.On(me) != null) DropHeld(me);
                else DropPoop(me);
            }
            else if (Time.time - pushStarted >= rocketCharge.Value)
            {
                pushing = false;
                StartRocket(me);
            }
        }

        private static bool Ground(Vector3 from, out Vector3 point)
        {
            bool found = Physics.Raycast(from, Vector3.down, out RaycastHit hit, Mathf.Infinity,
                HelperFunctions.terrainMapMask, QueryTriggerInteraction.Ignore);
            point = hit.point;
            return found;
        }

        private void DropPoop(Character me)
        {
            Vector3 from = me.HipPos();
            if (Time.time - lastPoop < 0.5f || !Ground(from, out Vector3 point)) return;
            lastPoop = Time.time;
            hintDismissed = true;
            int id = nextPoopId++;
            Poop.Spawn(me, id, from, point, PickUp, true);
            Send(me, Visual.Poop, id, from, point);
        }

        private void PickUp(Poop poop, Character me)
        {
            if (HeldPoop.On(me) != null || !Able(me)) return;
            if (me.data.currentItem != null) me.refs.items.EquipSlot(Zorro.Core.Optionable<byte>.None);
            int id = poop.Id;
            Destroy(poop.gameObject);
            HeldPoop.Hold(me, id, () => me.refs.afflictions.SubtractStatus(CharacterAfflictions.STATUSTYPE.Hunger, hungerRestored.Value));
            Send(me, Visual.PickUp, id, Vector3.zero, Vector3.zero);
        }

        private void UpdateHeldPoop(Character me)
        {
            HeldPoop poop = HeldPoop.On(me);
            if (poop == null) return;
            bool handsNeeded = me.data.isClimbingAnything || (me.data.currentItem != null && poop.Age > 1f);
            if (handsNeeded || !Able(me)) DropHeld(me);
            else if (!poop.Eating && poop.Age > 0.3f && UnityInput.Current.GetKeyDown(eatKey.Value) && TakesInput(me))
            {
                poop.Eat();
                Send(me, Visual.Eat, poop.Id, Vector3.zero, Vector3.zero);
            }
        }

        private void DropHeld(Character me)
        {
            HeldPoop poop = HeldPoop.On(me);
            if (poop == null) return;
            Vector3 from = poop.Position;
            int id = poop.Id;
            bool started = poop.Eating;
            poop.Remove();
            // A half-eaten one is just gone.
            if (started || !Ground(from, out Vector3 point)) from = point = Vector3.zero;
            else Poop.Spawn(me, id, from, point, PickUp, false);
            Send(me, Visual.Drop, id, from, point);
        }

        private void StartRocket(Character me)
        {
            if (Swing.Hooked) Unhook();
            DropHeld(me);
            me.refs.climbing.StopAnyClimbing();
            owner = me;
            hintDismissed = true;
            Swing.Flinging = false;
            Swing.Rocketing = true;
            Swing.RocketStarted = Time.time;
            if (NoFallDamage.Value) Swing.FallProtected = true;
            // The game's own ragdoll call, so everyone sees you go limp.
            me.Fall(rocketSeconds.Value + 1f, 12f);
            ShowRocket(me);
            Send(me, Visual.RocketOn, 0, Vector3.zero, Vector3.zero);
        }

        private void StopRocket(Character me)
        {
            Swing.Rocketing = false;
            // Limp time runs five times slower in the air, so swap what's left for a short stagger.
            me.refs.view.RPC("RPCA_UnFall", RpcTarget.All);
            me.Fall(0.4f);
            HideRocket(me.photonView.ViewID);
            Send(me, Visual.RocketOff, 0, Vector3.zero, Vector3.zero);
        }

        // ---- Visuals ----

        private void LateUpdate()
        {
            if (Swing.Hooked && Swing.Anchor != null && owner != null &&
                ropes.TryGetValue(owner.photonView.ViewID, out RopeVisual mine))
            {
                mine.Target = Swing.AnchorPoint;
                mine.Slack = Mathf.Max(0f, Swing.RopeLength - Vector3.Distance(owner.Center, Swing.AnchorPoint));
            }
            deadRopes.Clear();
            foreach (KeyValuePair<int, RopeVisual> pair in ropes)
                if (!pair.Value.Draw()) deadRopes.Add(pair.Key);
            foreach (int id in deadRopes) HideRope(id);
        }

        private string HintText(Character me)
        {
            if (pushing && Time.time - pushStarted > 0.25f)
                return "Hnnng" + new string('!', 1 + (int)(8f * (Time.time - pushStarted) / rocketCharge.Value));
            if (!showHint.Value || !Able(me)) return null;
            HeldPoop poop = HeldPoop.On(me);
            if (poop != null)
                return poop.Eating ? null : $"[{(eatKey.Value == KeyCode.Mouse0 ? "Left click" : eatKey.Value.ToString())}] eat    [{poopKey.Value}] drop";
            if (Swing.Hooked && Time.time - hookedAt < 6f)
                return $"Hold [Jump] to reel in    [Crouch] more rope    [{grappleKey.Value}] let go";
            return hintDismissed ? null : $"[{grappleKey.Value}] grapple    [{poopKey.Value}] poop, hold to blast off";
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            string text = HintText(Character.localCharacter);
            if (text == null) return;
            if (hintStyle == null)
                hintStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            hintStyle.fontSize = Mathf.Max(14, Screen.height / 45);
            Rect area = new Rect(0f, Screen.height * 0.62f, Screen.width, Screen.height * 0.06f);
            hintStyle.normal.textColor = Color.black;
            GUI.Label(new Rect(area.x + 2f, area.y + 2f, area.width, area.height), text, hintStyle);
            hintStyle.normal.textColor = Color.white;
            GUI.Label(area, text, hintStyle);
        }

        private void ShowRope(Character who, Vector3 target)
        {
            int id = who.photonView.ViewID;
            HideRope(id);
            ropes[id] = new RopeVisual(who, target);
        }

        private void HideRope(int id)
        {
            if (!ropes.TryGetValue(id, out RopeVisual rope)) return;
            rope.Destroy();
            ropes.Remove(id);
        }

        private void ShowRocket(Character who)
        {
            int id = who.photonView.ViewID;
            HideRocket(id);
            rockets[id] = RocketVisual.Attach(who);
        }

        private void HideRocket(int id)
        {
            if (!rockets.TryGetValue(id, out RocketVisual rocket)) return;
            if (rocket != null) rocket.Finish();
            rockets.Remove(id);
        }

        // ---- Network ----

        private static void Send(Character who, Visual kind, int number, Vector3 a, Vector3 b)
        {
            if (!PhotonNetwork.InRoom || PhotonNetwork.OfflineMode) return;
            PhotonNetwork.RaiseEvent(VisualEvent, new object[] { EventTag, who.photonView.ViewID, (byte)kind, number, a, b },
                RaiseEventOptions.Default, SendOptions.SendReliable);
        }

        private void OnPhotonEvent(EventData e)
        {
            if (e.Code != VisualEvent) return;
            // Never trust the shape of data from other players.
            if (!(e.CustomData is object[] d) || d.Length != 6 || !(d[0] is string tag) || tag != EventTag ||
                !(d[1] is int id) || !(d[2] is byte kind) || !(d[3] is int number) ||
                !(d[4] is Vector3 a) || !(d[5] is Vector3 b)) return;
            PhotonView view = PhotonView.Find(id);
            if (view == null || view.OwnerActorNr != e.Sender || view.IsMine ||
                !view.TryGetComponent(out Character who)) return;
            switch ((Visual)kind)
            {
                case Visual.RopeOff: HideRope(id); break;
                case Visual.RopeOn: ShowRope(who, a); break;
                case Visual.Poop: Poop.Spawn(who, number, a, b, null, true); break;
                case Visual.PickUp:
                    if (Poop.Remove(who, number)) HeldPoop.Hold(who, number, null);
                    break;
                case Visual.Eat: HeldPoop.On(who)?.Eat(); break;
                case Visual.Drop:
                    HeldPoop.On(who)?.Remove();
                    if (a != b) Poop.Spawn(who, number, a, b, null, false);
                    break;
                case Visual.RocketOn: ShowRocket(who); break;
                case Visual.RocketOff: HideRocket(id); break;
            }
        }
    }
}
