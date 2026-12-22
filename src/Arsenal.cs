using CG.Client.Player.Interactions;
using CG.Game;
using CG.Game.Player;
using CG.Objects;
using Photon.Pun;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using VoidMelee.Voidclaw;

namespace VoidMelee
{
    /// <summary>Which mouse buttons count for the weapon this frame.</summary>
    internal struct Buttons { public bool LeftHeld, LeftDown, Right, Middle, Blocked; }

    /// <summary>What one weapon does while you wield it. Damage is dealt by the host.</summary>
    internal abstract class Weapon
    {
        protected Arsenal Arsenal => Arsenal.Instance;
        internal abstract byte EquipAnimation { get; }
        /// <summary>True while the weapon itself moves you. It then stays out, whatever you pass on the way.</summary>
        internal virtual bool Moving => false;
        internal abstract void Tick(LocalPlayer player, Camera camera, Buttons buttons);
        internal virtual void Always(LocalPlayer player) { }
        internal virtual void Late(LocalPlayer player) { }
        internal virtual void Cancel(LocalPlayer player) { }
        internal virtual void Draw(Camera camera, GUIStyle style, float scale) { }
        internal abstract string Status();
        protected static string Wait(float ready) => Time.time >= ready ? "ready" : $"{Mathf.CeilToInt(ready - Time.time)}s";
    }

    /// <summary>The weapon you have equipped. It is not in your hands, so you can carry something else as well.</summary>
    public class Arsenal : MonoBehaviour
    {
        internal static Arsenal Instance;
        internal static Kind Kind { get; private set; }
        internal static int Mark { get; private set; }
        /// <summary>True while the weapon can be used: equipped, alive and in space. Inside a ship you only hold it, except the Lifeweaver.</summary>
        internal static bool Active { get; private set; }
        /// <summary>True while your hands are busy, so the weapon is out of the way.</summary>
        internal static bool Tucked { get; private set; }
        /// <summary>True while clicks are attacks.</summary>
        internal static bool Ready => Active && !Tucked;

        internal readonly HammerController Hammer = new HammerController();
        internal readonly LifeweaverController Mender = new LifeweaverController();
        private Weapon[] weapons;
        private Weapon Current => Kind == Kind.None ? null : weapons[(int)Kind - 1];

        private ClientGame session;
        private CarryableObject lastHeld;
        private readonly Dictionary<int, int> shellsIn = new Dictionary<int, int>(); // Shells left in hammers you put down
        private int skip;
        private bool busy, loggedError;
        private Kind returning;
        private int returningMark, returningShells;
        private bool returnToHand;
        private float nextShare;

        private GameObject holder;
        private float hiddenAt, tuck, handsUntil;
        private Vector3 home;
        private Quaternion homeTurn, lastLook;
        private Vector3 lastSpot, swayMove, swayTurn, swayMoveSpeed, swayTurnSpeed;
        private bool swayReady;
        private IRig rig;
        private Kind rigKind;
        private int rigMark;
        private GUIStyle style;
        private string notice;
        private float noticeEnd;

        private void Awake()
        {
            Instance = this;
            weapons = new Weapon[] { new ClawController(), new SwordController(), Hammer, Mender };
        }

        /// <summary>How much of the normal cooldown a warp or surge onto an object costs, rather than onto an enemy.</summary>
        internal const float TravelShare = 1f / 3f;

        /// <summary>
        /// The surface in the middle of your view, when it is nearer than the enemy in your sights (or there is none):
        /// a rock, a wreck, your own ship. False when the enemy comes first, or nothing is in reach.
        /// </summary>
        internal static bool LookPoint(LocalPlayer player, Transform eye, float reach, CG.Space.OrbitObject enemy, out Vector3 point, out Vector3 normal)
        {
            point = normal = Vector3.zero;
            float enemyAt = enemy != null ? Vector3.Distance(eye.position, Targets.Surface(enemy, eye.position, out _)) : float.MaxValue;
            RaycastHit[] hits = Physics.RaycastAll(eye.position, eye.forward, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
            foreach (RaycastHit hit in hits)
            {
                if (hit.distance < 1.5f || hit.collider == null || (player != null && hit.collider.transform.IsChildOf(player.transform))) continue;
                if (enemy != null && hit.collider.GetComponentInParent<CG.Space.OrbitObject>() == enemy) return false;
                if (hit.distance + 2f >= enemyAt) return false;
                point = hit.point;
                normal = hit.normal.sqrMagnitude > 0.01f ? hit.normal : -eye.forward;
                return true;
            }
            return false;
        }

        internal static bool InSpace(CG.Game.Player.Player person) => person != null && !person.IsDead && person.Locomotion != null && person.Locomotion.ZonedSpacePlatform == null;

        private const float Settle = 0.3f;
        private bool outside;
        private float changeAt;

        /// <summary>Whether you are out in space. Near an airlock or a hull the game changes its mind from frame to frame, so a change only counts once it lasts.</summary>
        private bool StayedInSpace(LocalPlayer player)
        {
            if (player.IsDead || player.Locomotion == null) return outside = false;
            bool now = player.Locomotion.ZonedSpacePlatform == null;
            if (now == outside || (outside && Current != null && Current.Moving)) changeAt = Time.time + Settle;
            else if (Time.time >= changeAt) outside = now;
            return outside;
        }

        // In these the weapon would be in the way of what you look at
        private const InteractionMode Hidden = InteractionMode.TerminalScreen | InteractionMode.ControllingShip | InteractionMode.Seated | InteractionMode.SeatedFreeLook
            | InteractionMode.ControllingTurret | InteractionMode.InCloneTube | InteractionMode.ShipThirdPerson | InteractionMode.UsingPeriscope | InteractionMode.WaitingForRespawn;

        private static bool CanShow(LocalPlayer player) =>
            !player.IsDead && !player.IsInTerminal && (player.InteractionState == null || (player.InteractionState.ActiveModes & Hidden) == 0);

        // The button, lever or repair that you are holding
        private static readonly System.Reflection.FieldInfo pressing = HarmonyLib.AccessTools.Field(typeof(EnvironmentInteract), "currentInteractable");

        /// <summary>Whether you carry, press, repair, solve or wave at something. The weapon would look like a third hand.</summary>
        private bool HandsBusy(LocalPlayer player)
        {
            if (Kind == Kind.None) { handsUntil = 0f; return false; }
            bool now = player.Payload != null || (player.InteractionState != null && (player.InteractionState.ActiveModes & InteractionMode.Cryptic) != 0);
            if (!now && player.Locomotion != null)
            {
                EnvironmentInteract press = player.Locomotion.GetAbility<EnvironmentInteract>();
                ExpressEmote emote = player.Locomotion.GetAbility<ExpressEmote>();
                now = (press != null && pressing != null && pressing.GetValue(press) as UnityEngine.Object != null) || (emote != null && emote.IsActive);
            }
            if (now) handsUntil = Time.time + 0.35f; // Your hands need a moment to get out of view too
            return Time.time < handsUntil;
        }

        private static string Title(Kind kind) => kind == Kind.SiegeHammer ? "Siege Hammer" : kind.ToString();

        internal void Notice(string text) { notice = text; noticeEnd = Time.time + 3f; }

        private void Update()
        {
            try { Tick(); }
            catch (Exception e)
            {
                if (!loggedError) Plugin.Log.LogError("Weapon stopped working: " + e);
                loggedError = true;
                try { Current?.Cancel(LocalPlayer.Instance); } catch (Exception) { /* Already reported */ }
            }
        }

        private void LateUpdate()
        {
            LocalPlayer player = LocalPlayer.Instance;
            if (player != null) Current?.Late(player);
        }

        private void Tick()
        {
            LocalPlayer player = LocalPlayer.Instance;
            if (ClientGame.Current != session)
            {
                // A new run starts with nothing
                session = ClientGame.Current;
                Weapon old = Current;
                Kind = Kind.None;
                shellsIn.Clear();
                lastHeld = null;
                Implants.Reset();
                CrewWeapons.Clear();
                old?.Cancel(player);
            }
            Implants.Tick(player);
            Body.Tick(player);
            if (player == null) { Active = Tucked = false; UpdateView(null); return; }
            if (player.IsDead && Kind != Kind.None) PutAway(player, false);

            // The cursor is free whenever a menu, terminal or the chat is open.
            bool canUse = Cursor.lockState == CursorLockMode.Locked && !player.IsInTerminal && !player.IsDead;
            UpdateEquipping(player, canUse);

            bool inSpace = StayedInSpace(player);
            Active = Kind != Kind.None && (inSpace || (Kind == Kind.Lifeweaver && !player.IsDead)); // The Lifeweaver works inside the ship too
            Tucked = HandsBusy(player);
            Camera camera = Camera.main;
            UpdateView(Kind != Kind.None && CanShow(player) ? camera : null);
            foreach (Weapon weapon in weapons) weapon.Always(player);
            if (canUse && Kind == Kind.SiegeHammer && BepInEx.UnityInput.Current.GetKeyDown(Plugin.ReloadKey.Value)) Hammer.Reload(player, true);

            if (!Ready)
            {
                Current?.Cancel(player);
                // Only when the click was not meant for something else
                Mouse click = Mouse.current;
                if (!Active && !Tucked && Kind != Kind.None && canUse && CanShow(player) && click != null && player.Payload == null && (player.RaycastHandler == null || player.RaycastHandler.Current == null)
                    && (click.leftButton.wasPressedThisFrame || click.rightButton.wasPressedThisFrame || click.middleButton.wasPressedThisFrame))
                    Notice($"You can't use the {Title(Kind)} inside a ship");
                if (Kind != Kind.None && canUse && player.Payload != null && BepInEx.UnityInput.Current.GetKeyDown(Plugin.DropKey.Value)) player.ReleaseCarryable();
                return;
            }
            if (camera == null) return;
            var buttons = new Buttons { Blocked = !canUse };
            Mouse mouse = Mouse.current;
            if (canUse && mouse != null)
            {
                // Looking at something you can pick up: the click belongs to that. Anything else you look at does not stop an attack.
                var seen = player.RaycastHandler != null ? player.RaycastHandler.Current : null;
                bool overItem = seen != null && seen.GetComponentInParent<CarryableObject>() != null;
                // Inside the ship, a click on a button, lever or console is for that, not for the Lifeweaver
                bool forShip = !outside && seen != null;
                buttons.LeftDown = mouse.leftButton.isPressed; // Also over an item, so that a charge is not let go by accident
                buttons.LeftHeld = mouse.leftButton.isPressed && !overItem && !forShip;
                buttons.Right = mouse.rightButton.wasPressedThisFrame && !forShip;
                buttons.Middle = mouse.middleButton.wasPressedThisFrame && !forShip;
            }
            // F as well, unless it is meant for a door, seat or item
            if (canUse && BepInEx.UnityInput.Current.GetKeyDown(Plugin.SpecialKey.Value)
                && (Plugin.SpecialKey.Value != KeyCode.F || player.RaycastHandler == null || player.RaycastHandler.Current == null)) buttons.Middle = true;
            Current.Tick(player, camera, buttons);
        }

        // ---- Equipping

        private void UpdateEquipping(LocalPlayer player, bool canUse)
        {
            CarryableObject held = player.Payload;
            bool pressed = canUse && BepInEx.UnityInput.Current.GetKeyDown(Plugin.EquipKey.Value);
            if (busy) return;
            if (held != lastHeld)
            {
                lastHeld = held;
                if (held != null && held.ViewID != skip && Kind == Kind.None && Plugin.EquipOnPickup.Value && Items.IsWeapon(held, out Kind kind, out int mark))
                {
                    StartCoroutine(Equip(player, held, kind, mark));
                    return;
                }
                if (held != null) skip = 0; // Picking the same one up again equips it
            }
            // With full hands the same key lets go of what you carry. F is the game's use key, so if someone picks it, doors and items come first.
            if (canUse && Kind != Kind.None && held == null && BepInEx.UnityInput.Current.GetKeyDown(Plugin.UnequipKey.Value)
                && (Plugin.UnequipKey.Value != KeyCode.F || player.RaycastHandler == null || player.RaycastHandler.Current == null))
            {
                PutAway(player, true);
                return;
            }
            if (!pressed) { ShareNow(false); return; }
            if (held != null && Items.IsImplant(held, out Implant implant))
            {
                if (Implants.Count(implant) >= Implants.Most) Notice("You already have 3 of these");
                else StartCoroutine(Install(player, held, implant));
            }
            else if (held != null && Items.IsWeapon(held, out Kind kind, out int mark)) StartCoroutine(Equip(player, held, kind, mark));
        }

        private IEnumerator Equip(LocalPlayer player, CarryableObject item, Kind kind, int mark)
        {
            busy = true;
            int id = item.ViewID;
            yield return Use(player, item, id);
            busy = false;
            if (!used) yield break;
            Kind = kind;
            Mark = mark;
            int full = HammerController.Capacity(mark);
            Hammer.Shells = shellsIn.TryGetValue(id, out int left) ? Mathf.Min(left, full) : full;
            shellsIn.Remove(id);
            ShareNow(true);
        }

        private IEnumerator Install(LocalPlayer player, CarryableObject item, Implant implant)
        {
            busy = true;
            yield return Use(player, item, item.ViewID);
            busy = false;
            if (!used) yield break;
            Implants.Add(player, implant);
            ClawNet.ToHost(ClawOp.LearnImplant, (byte)implant);
            Notice(Implants.Name(implant) + " installed");
            ShareNow(true);
        }

        private bool used;

        /// <summary>Lets go of an item and removes it from the game for everyone.</summary>
        private IEnumerator Use(LocalPlayer player, CarryableObject item, int id)
        {
            used = false;
            player.ReleaseCarryable();
            float limit = Time.time + 2f;
            while (player.Payload == item && item != null && Time.time < limit) yield return null;
            if (item == null || player == null || player.Payload == item) yield break;
            yield return new WaitForSeconds(0.1f); // Lets the release finish on every computer
            if (item == null || item.IsBeingCarried) yield break; // Someone else was quicker
            used = true;
            ClawNet.ToAll(ClawOp.Consume, id);
        }

        /// <summary>Turns the weapon back into an item.</summary>
        internal void PutAway(LocalPlayer player, bool toHand)
        {
            Current?.Cancel(player);
            returning = Kind;
            returningMark = Mark;
            returningShells = Hammer.Shells;
            returnToHand = toHand && player.Payload == null;
            Kind = Kind.None;
            ShareNow(true);
            Vector3 at = player.transform.position + player.transform.up * 1.1f + player.transform.forward * 0.7f;
            ClawNet.ToHost(ClawOp.Return, (byte)returning, returningMark, at);
        }

        /// <summary>The host made the item for the weapon that you put away.</summary>
        internal void Returned(int viewId)
        {
            if (returning == Kind.None) return;
            if (viewId < 0)
            {
                // It could not be made, so keep the weapon rather than lose it
                Kind = returning;
                Mark = returningMark;
                returning = Kind.None;
                Notice("Could not put it away here");
                ShareNow(true);
                return;
            }
            if (returning == Kind.SiegeHammer) shellsIn[viewId] = returningShells;
            returning = Kind.None;
            skip = viewId;
            if (returnToHand) StartCoroutine(TakeInHand(viewId));
        }

        private static IEnumerator TakeInHand(int viewId)
        {
            float limit = Time.time + 3f;
            while (PhotonView.Find(viewId) == null && Time.time < limit) yield return null;
            yield return null;
            PhotonView view = PhotonView.Find(viewId);
            CarryableObject item = view != null ? view.GetComponent<CarryableObject>() : null;
            LocalPlayer player = LocalPlayer.Instance;
            if (item != null && player != null && !player.IsDead && player.Payload == null && !item.IsBeingCarried) player.TryInsertCarryable(item);
        }

        /// <summary>Tells the crew what you wield. Repeated now and then for people who join later.</summary>
        private void ShareNow(bool now)
        {
            if (!now && (Time.time < nextShare || (Kind == Kind.None && Implants.Count(Implant.Servo) == 0))) return;
            nextShare = Time.time + 8f;
            if (PhotonNetwork.InRoom) ClawNet.ToAll(ClawOp.Wield, (byte)Kind, Mark, Implants.Count(Implant.Servo));
        }

        // ---- What you see

        /// <summary>Plays an animation in your view and on the weapon that your crew mates see.</summary>
        internal void Animate(byte mode)
        {
            if (rig != null) rig.Play(mode);
            ClawNet.ShareAnimation(mode);
        }

        private void UpdateView(Camera camera)
        {
            tuck = Kind == Kind.None ? 0f : Mathf.MoveTowards(tuck, Tucked ? 1f : 0f, Time.deltaTime / 0.2f);
            if (tuck >= 1f)
            {
                swayReady = false;
                if (holder != null) holder.SetActive(false);
                hiddenAt = Time.time; // It comes back up the way it went, without being drawn again
                return;
            }
            if (camera == null)
            {
                swayReady = false;
                if (holder != null && holder.activeSelf) { holder.SetActive(false); hiddenAt = Time.time; }
                return;
            }
            bool fresh = false;
            if (holder == null || rigKind != Kind || rigMark != Mark)
            {
                if (holder != null) Destroy(holder);
                holder = new GameObject("VoidMeleeView");
                GameObject model = Rigs.Build(Kind, Mark);
                model.transform.SetParent(holder.transform, false);
                rig = model.GetComponent<IRig>();
                rig.Speed = Marks.Speed(Mark);
                rig.FirstPerson = true;
                rigKind = Kind;
                rigMark = Mark;
                foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                fresh = true;
            }
            if (!holder.activeSelf)
            {
                holder.SetActive(true);
                if (Time.time > hiddenAt + 1f) fresh = true; // Not after a blink, or you would keep drawing it
            }
            if (holder.transform.parent != camera.transform)
            {
                holder.transform.SetParent(camera.transform, false);
                bool claw = Kind == Kind.Voidclaw, sword = Kind == Kind.Thunderbringer;
                home = claw ? new Vector3(-0.23f, -0.17f, 0.56f) : sword ? new Vector3(-0.27f, -0.27f, 0.50f) : Kind == Kind.Lifeweaver ? new Vector3(-0.25f, -0.26f, 0.50f) : new Vector3(-0.27f, -0.23f, 0.55f);
                homeTurn = claw ? Quaternion.Euler(-13f, 13f, 0f) : sword ? Quaternion.Euler(-48f, 14f, -12f) : Kind == Kind.Lifeweaver ? Quaternion.Euler(-38f, 12f, -8f) : Quaternion.Euler(-4f, 7f, 0f);
            }
            float down = tuck * tuck * (3f - 2f * tuck); // Tucked away means lowered out of view
            Vector3 at = home;
            if (Kind == Kind.Thunderbringer || Kind == Kind.Lifeweaver)
            {
                // There is no hand round the grip, so it stays just below the bottom of the screen and only the blade shows
                Vector3 top = homeTurn * new Vector3(0f, 0f, 0.16f); // Top of the grip, just under the guard
                float edge = -(at.z + top.z) * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) - 0.02f;
                at.y = Mathf.Min(at.y, edge - top.y);
            }
            Sway(camera);
            holder.transform.localPosition = at + swayMove + new Vector3(-0.10f, -0.60f, -0.20f) * down;
            holder.transform.localRotation = Quaternion.Euler(50f * down, 0f, 0f) * Quaternion.Euler(swayTurn) * homeTurn;
            if (fresh) Animate(Current.EquipAnimation);
        }

        /// <summary>The weapon lags a little behind where you look and how you move, then catches up.</summary>
        private void Sway(Camera camera)
        {
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Transform c = camera.transform;
            Vector3 turnAim = Vector3.zero, moveAim = Vector3.zero;
            if (swayReady)
            {
                Vector3 e = (Quaternion.Inverse(lastLook) * c.rotation).eulerAngles;
                float pitch = Mathf.DeltaAngle(0f, e.x) / dt, yaw = Mathf.DeltaAngle(0f, e.y) / dt; // Degrees a second
                turnAim = new Vector3(Mathf.Clamp(-pitch * 0.02f, -6f, 6f), Mathf.Clamp(-yaw * 0.025f, -7f, 7f), Mathf.Clamp(yaw * 0.02f, -5f, 5f));
                Vector3 speed = c.InverseTransformDirection(c.position - lastSpot) / dt;
                moveAim = Vector3.ClampMagnitude(-speed * 0.003f, 0.035f); // A warp or lunge only pulls it back so far
            }
            else { swayMove = swayTurn = swayMoveSpeed = swayTurnSpeed = Vector3.zero; }
            lastLook = c.rotation;
            lastSpot = c.position;
            swayReady = true;
            Spring.Step(ref swayTurn, ref swayTurnSpeed, turnAim, 11f, 0.55f, dt);
            Spring.Step(ref swayMove, ref swayMoveSpeed, moveAim, 9f, 0.6f, dt);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            LocalPlayer player = LocalPlayer.Instance;
            if (player == null) return;
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
            float s = Screen.height / 1080f;
            style.fontSize = Mathf.RoundToInt(17 * s);
            Color color = Kind == Kind.Thunderbringer ? new Color(1f, 0.62f, 0.55f) : Kind == Kind.SiegeHammer ? new Color(0.92f, 0.94f, 1f) : Kind == Kind.Lifeweaver ? new Color(0.55f, 1f, 0.68f) : new Color(0.60f, 0.78f, 1f);

            Camera camera = Camera.main;
            if (Active && camera != null)
            {
                Current.Draw(camera, style, s);
                style.normal.textColor = color;
                GUI.Label(new Rect(0, Screen.height - 150 * s, Screen.width, 60 * s), Tucked ? Title(Kind) + " tucked away while you use your hands" : Current.Status(), style);
            }
            string hint = Time.time < noticeEnd ? notice : null;
            if (hint == null && !busy && player.Payload != null && Items.IsImplant(player.Payload, out _)) hint = $"{Plugin.EquipKey.Value.ToString().Replace("Alpha", "")}: install";
            if (hint == null) return;
            style.normal.textColor = color;
            GUI.Label(new Rect(0, Screen.height - 210 * s, Screen.width, 40 * s), hint, style);
        }
    }

    /// <summary>Holds your body still or moves it, without the game treating it as a crash.</summary>
    internal static class Body
    {
        private static bool held, waiting, oldNoMove, oldNoCollide, oldImpact;
        private static float restoreAt;

        internal static void Hold(LocalPlayer player)
        {
            if (held) return;
            CustomCharacterLocomotion body = player.Locomotion;
            oldNoMove = body.DisableMovement;
            oldNoCollide = body.IgnoreCollisions;
            if (!waiting) oldImpact = body.AllowImpactDamage;
            held = true;
            waiting = false;
            body.AllowImpactDamage = false;
            body.IgnoreCollisions = true;
            body.DisableMovement = true;
            player.Velocity = Vector3.zero;
        }

        internal static void LetGo(LocalPlayer player)
        {
            if (!held) return;
            held = false;
            waiting = true;
            restoreAt = Time.time + 2f; // Grace, so that brushing a hull on the way out does not hurt
            if (player == null || player.Locomotion == null) { waiting = false; return; }
            player.Locomotion.DisableMovement = oldNoMove;
            player.Locomotion.IgnoreCollisions = oldNoCollide;
            player.Velocity = Vector3.zero;
        }

        internal static void Tick(LocalPlayer player)
        {
            if (!waiting || Time.time < restoreAt) return;
            waiting = false;
            if (player != null && player.Locomotion != null) player.Locomotion.AllowImpactDamage = oldImpact;
        }
    }

    /// <summary>The weapons that you see your crew mates holding.</summary>
    public class CrewWeapons : MonoBehaviour
    {
        private class Shown { public Kind Kind; public int Mark; public GameObject Model; public IRig Rig; public Transform Hand; }
        private static readonly Dictionary<int, Shown> crew = new Dictionary<int, Shown>();

        internal static void Set(int actor, Kind kind, int mark)
        {
            if (crew.TryGetValue(actor, out Shown old))
            {
                if (old.Kind == kind && old.Mark == mark) return;
                if (old.Model != null) Destroy(old.Model);
                crew.Remove(actor);
            }
            if (kind == Kind.None || actor == PhotonNetwork.LocalPlayer.ActorNumber) return;
            crew[actor] = new Shown { Kind = kind, Mark = mark };
        }

        internal static void Play(int actor, byte mode)
        {
            if (crew.TryGetValue(actor, out Shown shown) && shown.Rig != null) shown.Rig.Play(mode);
        }

        internal static void Clear()
        {
            foreach (Shown shown in crew.Values) if (shown.Model != null) Destroy(shown.Model);
            crew.Clear();
        }

        private void LateUpdate()
        {
            if (crew.Count == 0 || ClientGame.Current == null) return;
            foreach (KeyValuePair<int, Shown> entry in crew)
            {
                Shown shown = entry.Value;
                CG.Game.Player.Player person = ClientGame.Current.GetPlayerCharacterByActorNumber(entry.Key);
                bool visible = person != null && !person.IsDead && person.Payload == null; // Hands full: tucked away
                if (shown.Model != null && shown.Model.activeSelf != visible) shown.Model.SetActive(visible);
                if (!visible) continue;
                if (shown.Model == null)
                {
                    shown.Model = new GameObject("CrewWeapon");
                    GameObject model = Rigs.Build(shown.Kind, shown.Mark);
                    model.transform.SetParent(shown.Model.transform, false);
                    shown.Rig = model.GetComponent<IRig>();
                    shown.Rig.Speed = Marks.Speed(shown.Mark);
                }
                if (shown.Hand == null)
                    foreach (Animator animator in person.GetComponentsInChildren<Animator>())
                        if (animator.isHuman && (shown.Hand = animator.GetBoneTransform(HumanBodyBones.LeftHand)) != null) break;
                Transform body = person.transform;
                Vector3 at = shown.Hand != null ? shown.Hand.position : body.position + body.up * 1.1f - body.right * 0.35f + body.forward * 0.3f;
                shown.Model.transform.SetPositionAndRotation(at, body.rotation * Quaternion.Euler(shown.Kind == Kind.Thunderbringer || shown.Kind == Kind.Lifeweaver ? -40f : -5f, 0f, 0f));
            }
        }
    }
}
