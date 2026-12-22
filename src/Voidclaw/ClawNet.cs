using CG.Ship.Object;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Linq;
using UnityEngine;
using VoidManager.ModMessages;
using VoidMelee.Model;
using CarryableObject = CG.Objects.CarryableObject;

namespace VoidMelee.Voidclaw
{
    internal enum ClawOp : byte
    {
        // To the host
        Latch, Tear, Unlatch, Slash, Blast, Singularity,
        SwordSlash, Impale, Storm,
        Punch, LungeBlast, LungeHit, Discharge,
        Return, LearnImplant,
        // To everyone
        WarpEffect, BlastEffect, SingularityEffect, StormEffect, ShockEffect, ShrapnelEffect,
        Animation, Wield, Consume, Returned, TakeAmmo, Shatter,
        Impaled, ChainEffect, ConeEffect,
        MendStrike, Mend, ShieldBoost, Bulwark, MendCharge, MendEffect, BulwarkEffect,
        MendPulse, PulseEffect, PulseReport, FixDefect
    }

    /// <summary>Messages between players who have the mod, for every weapon.</summary>
    public class ClawNet : ModMessage
    {
        private static readonly string Id = GetIdentifier(typeof(ClawNet));

        internal static void ToHost(ClawOp op, params object[] data)
        {
            object[] message = new object[] { (byte)op }.Concat(data).ToArray();
            if (PhotonNetwork.IsMasterClient) Receive(message, PhotonNetwork.LocalPlayer);
            else if (PhotonNetwork.InRoom) Send(Plugin.Guid, Id, ReceiverGroup.MasterClient, message, true);
        }

        internal static void ToAll(ClawOp op, params object[] data)
        {
            object[] message = new object[] { (byte)op }.Concat(data).ToArray();
            Receive(message, PhotonNetwork.LocalPlayer);
            if (PhotonNetwork.InRoom) Send(Plugin.Guid, Id, ReceiverGroup.Others, message, true);
        }

        /// <summary>Shows one of your animations to the rest of the crew.</summary>
        internal static void ShareAnimation(byte mode)
        {
            if (PhotonNetwork.InRoom) Send(Plugin.Guid, Id, ReceiverGroup.Others, new object[] { (byte)ClawOp.Animation, mode }, true);
        }

        public override void Handle(object[] arguments, Player sender) => Receive(arguments, sender);

        private static T Find<T>(object viewId) where T : Component
        {
            PhotonView view = PhotonView.Find((int)viewId);
            return view != null ? view.GetComponent<T>() : null;
        }

        private static void Receive(object[] a, Player sender)
        {
            try
            {
                var op = (ClawOp)(byte)a[0];
                switch (op)
                {
                    case ClawOp.WarpEffect: Effects.Warp((Vector3)a[1], (Vector3)a[2]); break;
                    case ClawOp.BlastEffect: Effects.Blast((Vector3)a[1], (float)a[2]); break;
                    case ClawOp.SingularityEffect: Singularity.Open((Vector3)a[1], (float)a[2], (bool)a[3]); break;
                    case ClawOp.StormEffect: foreach (Vector3 end in (Vector3[])a[2]) Effects.Bolt((Vector3)a[1], end); break;
                    case ClawOp.ShockEffect: Effects.Shock((Vector3)a[1], (Vector3)a[2], (float)a[3]); break;
                    case ClawOp.ShrapnelEffect: Effects.Shrapnel((Vector3)a[1], (Vector3)a[2], (float)a[3], (float)a[4]); break;
                    case ClawOp.ConeEffect: Effects.Cone((Vector3)a[1], (Vector3)a[2], (float)a[3], (float)a[4]); break;
                    case ClawOp.PulseReport:
                        if ((int)a[1] == PhotonNetwork.LocalPlayer.ActorNumber && Arsenal.Instance != null) Arsenal.Instance.Mender.Report((int)a[2], (int)a[3]);
                        break;
                    case ClawOp.FixDefect: LifeweaverController.FixDefectAt((Vector3)a[1]); break;
                    case ClawOp.PulseEffect: Effects.Pulse((Vector3)a[1], (float)a[2]); break;
                    case ClawOp.MendEffect: Effects.Mend((Vector3)a[1], (Vector3)a[2], (float)a[3]); break;
                    case ClawOp.BulwarkEffect: Effects.Bulwark((Vector3)a[1], (float)a[2]); break;
                    case ClawOp.Animation: CrewWeapons.Play(sender.ActorNumber, (byte)a[1]); break;
                    case ClawOp.Wield:
                        CrewWeapons.Set(sender.ActorNumber, (Kind)(byte)a[1], (int)a[2]);
                        if (ClawHost.Instance != null) ClawHost.Instance.Wields(sender.ActorNumber, (Kind)(byte)a[1], (int)a[2], (int)a[3]);
                        break;
                    case ClawOp.Consume:
                    {
                        // Only the computer that owns an item can remove it
                        CarryableObject item = Find<CarryableObject>(a[1]);
                        if (item != null && item.photonView.IsMine) CG.Network.ObjectFactory.DestroyCloneStarObject(item);
                        break;
                    }
                    case ClawOp.Returned:
                        if ((int)a[1] == PhotonNetwork.LocalPlayer.ActorNumber && Arsenal.Instance != null) Arsenal.Instance.Returned((int)a[2]);
                        break;
                    case ClawOp.TakeAmmo:
                    {
                        ResourceContainer crate = Find<ResourceContainer>(a[1]);
                        if (crate != null && crate.photonView.IsMine) crate.SetAmount(Mathf.Max(0f, crate.Amount - (float)a[2]));
                        break;
                    }
                    case ClawOp.Shatter: Weakened.Shatter((int)a[1], (float)a[2]); break;
                    case ClawOp.Impaled: Weakened.Impale((int)a[1], (float)a[2]); break;
                    case ClawOp.ChainEffect:
                    {
                        var path = (Vector3[])a[1];
                        for (int i = 1; i < path.Length; i++) Effects.Bolt(path[i - 1], path[i]);
                        break;
                    }
                    default:
                        if (PhotonNetwork.IsMasterClient && ClawHost.Instance != null) ClawHost.Instance.Receive(op, a, sender);
                        break;
                }
            }
            catch (Exception e) { Plugin.Log.LogError("Bad weapon message: " + e); }
        }
    }
}
