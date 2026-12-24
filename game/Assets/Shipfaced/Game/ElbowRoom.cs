using System.Collections.Generic;
using Shipfaced.Net;
using UnityEngine;

namespace Shipfaced.Game
{
    // Crewmates up close, on the Net object: two bodies on a small deck push each other apart instead of standing in one place,
    // and a crewmate whose head this window's camera is inside is not drawn until it is out again.
    public sealed class ElbowRoom : MonoBehaviour
    {
        const float BodiesM = 0.62f, RoomyM = 0.9f, PushSpeed = 2.2f, UnseenWithinM = 0.7f, SeenAgainM = 0.8f, HeadUpM = 0.45f, LevelM = 1.2f;

        internal NetSession Session;
        internal PlayerSync Players;
        internal PlayerController Player;
        internal CameraRig Rig;

        readonly Dictionary<int, Renderer[]> unseen = new Dictionary<int, Renderer[]>();
        readonly List<int> gone = new List<int>();

        void LateUpdate()
        {
            if (Player == null || Players == null) return;
            Player.Shoved = Vector3.zero;
            float bodies = Shipfaced.Sim.Pressure.On && !Shipfaced.Sim.HoldRoute.OnStair(Player.transform.position) ? RoomyM : BodiesM;   // a person playing sees more of a mate a step further off
            if (!Session.InSession) { ShowAll(); return; }
            Vector3 me = Player.transform.position, eye = Rig != null ? Rig.transform.position : Player.Eye;
            foreach (int id in Session.PlayerIds)
            {
                if (id == Session.LocalId) continue;
                Transform a = Players.AvatarOf(id);
                if (a == null) continue;
                Vector3 d = me + Vector3.up * 0.85f - a.position;   // an avatar's own middle is 0.85 m up
                float up = Mathf.Abs(d.y);
                d.y = 0f;
                if (up < LevelM && d.magnitude < bodies && !Players.IsSwimming(id))
                {
                    Vector3 away = d.sqrMagnitude > 1e-4f ? d.normalized : (Session.LocalId < id ? Vector3.right : Vector3.left);
                    Player.Shoved += away * (PushSpeed * (1f - d.magnitude / bodies));
                }
                // The head is wide and the camera is at its height: the flat distance to its middle decides.
                Vector3 h = eye - (a.position + Vector3.up * HeadUpM);
                bool hidden = unseen.ContainsKey(id), hide = h.magnitude < (hidden ? SeenAgainM : UnseenWithinM);
                if (hide != hidden) Show(id, a, !hide);
            }
            gone.Clear();
            foreach (int id in unseen.Keys) if (Players.AvatarOf(id) == null) gone.Add(id);
            foreach (int id in gone) unseen.Remove(id);
        }

        void Show(int id, Transform avatar, bool show)
        {
            if (!show) unseen[id] = avatar.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer r in unseen[id]) if (r != null) r.forceRenderingOff = !show;
            if (show) unseen.Remove(id);
        }

        void ShowAll()
        {
            foreach (var all in unseen.Values) foreach (Renderer r in all) if (r != null) r.forceRenderingOff = false;
            unseen.Clear();
        }
    }
}
