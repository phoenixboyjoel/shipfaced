using Shipfaced.Net;
using UnityEngine;

namespace Shipfaced.Game
{
    // Grab, hold, drop and throw shared props, and hook floaters back aboard. Everything is a request: a grab goes through
    // PropSync.RequestGrab and the prop moves only once the host has granted it; drop and throw are release requests
    // carrying a velocity; a hook is FloaterSync.RequestHook, which the host checks and flies. A swimmer cannot grab or
    // hook, and going overboard drops what was held. With input enabled: left mouse grabs or drops, right mouse throws (E, routed
    // through PlayerController, hooks).
    [DefaultExecutionOrder(20)]
    [RequireComponent(typeof(PlayerController))]
    public sealed class Carry : MonoBehaviour
    {
        public const float ReachM = 3.2f, HoldDistanceM = 1.9f, ThrowSpeed = 10f;
        public const float HookRangeM = 16f, HookConeDeg = 9f;

        internal PropSync Props;
        internal FloaterSync Floaters;

        public NetProp Held => Props != null ? Props.HeldByLocal : null;
        public Vector3 HoldPoint => player.Eye + player.LookDirection * HoldDistanceM;
        public string Prompt { get; private set; } = "";

        PlayerController player;
        CharacterController cc;
        NetProp ignoring;   // the held prop, whose collisions with the player's own capsule are off

        void Awake()
        {
            player = GetComponent<PlayerController>();
            cc = GetComponent<CharacterController>();
            player.WentOverboard += Drop;
        }

        // Asks for the prop under the crosshair within reach. True when this machine now counts it as held
        // (a joiner's request is still waiting for the host's answer).
        public bool TryGrab()
        {
            if (Props == null || player.Swimming || Held != null) return false;
            // The player's own capsule is on the Ignore Raycast layer, which the default mask leaves out.
            if (!Physics.Raycast(player.Eye, player.LookDirection, out RaycastHit hit, ReachM, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            if (hit.rigidbody == null) return false;
            var p = hit.rigidbody.GetComponent<NetProp>();
            if (p == null || p.Mode != PropMode.Free) return false;
            Props.RequestGrab(p);
            return Props.HeldByLocal == p;
        }

        public void Drop()
        {
            if (Held != null) Props.RequestRelease(Held, Vector3.zero);
        }

        public void Throw()
        {
            if (Held != null) Props.RequestRelease(Held, player.LookDirection * ThrowSpeed);
        }

        // Asks the host to hook the floater nearest the crosshair (within HookRangeM and HookConeDeg). False when there is none.
        public bool TryHook()
        {
            if (Props == null || Floaters == null || player.Swimming || Held != null) return false;
            NetProp f = AimedFloater();
            if (f == null) return false;
            Floaters.RequestHook(f);
            return true;
        }

        NetProp AimedFloater()
        {
            NetProp best = null;
            float bestAngle = HookConeDeg;
            Vector3 eye = player.Eye, look = player.LookDirection;
            foreach (var p in Props.All)
            {
                if (!p.Floating) continue;
                Vector3 v = p.transform.position - eye;
                if (v.magnitude > HookRangeM) continue;
                float a = Vector3.Angle(look, v);
                if (a <= bestAngle) { bestAngle = a; best = p; }
            }
            return best;
        }

        // Before the physics step (PropSync drives the held prop in its own FixedUpdate, also before the step).
        void FixedUpdate()
        {
            NetProp h = Held;
            if (h == ignoring || !cc.enabled) return;
            if (ignoring != null && ignoring.Collider != null && ignoring.Collider.enabled) Physics.IgnoreCollision(ignoring.Collider, cc, false);
            if (h != null && h.Collider != null && h.Collider.enabled) Physics.IgnoreCollision(h.Collider, cc, true);
            ignoring = h;
        }

        void Update()
        {
            if (Props == null) return;
            Prompt = !player.Swimming && Held == null && AimedFloater() != null ? "E: hook it aboard" : "";
            if (!player.InputEnabled || Cursor.lockState != CursorLockMode.Locked || player.CursorJustLocked) return;
            if (Input.GetMouseButtonDown(0)) { if (Held != null) Drop(); else TryGrab(); }
            if (Input.GetMouseButtonDown(1)) Throw();
        }
    }
}
