using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival.Fuses
{
    [DisallowMultipleComponent]
    public sealed class FusePowerRequirement : MonoBehaviour
    {
        [SerializeField] private FuseSocket[] sockets = Array.Empty<FuseSocket>();
        private readonly HashSet<FuseSocket> required = new();
        private readonly HashSet<Fuse> poweredTokens = new();
        private bool valid;

        public int RequiredCount => required.Count;
        public int PoweredCount { get; private set; }
        public bool IsPowered { get; private set; }
        public event Action<FusePowerRequirement, bool> PowerChanged;
        public event Action<FusePowerRequirement> ProgressChanged;

        private void OnEnable()
        {
            required.Clear();
            valid = sockets != null && sockets.Length > 0;
            if (sockets != null)
            {
                foreach (var socket in sockets)
                {
                    if (!socket)
                    {
                        valid = false;
                        continue;
                    }
                    if (!required.Add(socket))
                    {
                        Debug.LogWarning("Duplicate socket ignored in power requirement.", this);
                        continue;
                    }
                    socket.PowerChanged += OnSocketChanged;
                }
            }
            if (!valid) Debug.LogWarning("Power requirement needs at least one socket and no missing references.", this);
            Evaluate();
        }

        private void OnDisable()
        {
            foreach (var socket in required)
                if (socket) socket.PowerChanged -= OnSocketChanged;
            valid = false;
            Evaluate();
        }

        private void OnSocketChanged(FuseSocket socket, bool powered) => Evaluate();

        private void Update()
        {
            // Destroying a socket does not emit a power transition.
            foreach (var socket in required)
            {
                if (socket || !valid) continue;
                Debug.LogWarning("Required socket was destroyed. Power disconnected.", this);
                Evaluate();
                break;
            }
        }

        private void Evaluate()
        {
            poweredTokens.Clear();
            foreach (var socket in required)
            {
                if (!socket) valid = false;
                else if (valid && socket.IsPowered) poweredTokens.Add(socket.InstalledFuse);
            }
            int count = valid ? poweredTokens.Count : 0;
            bool powered = valid && count == RequiredCount;
            bool powerChanged = powered != IsPowered;
            bool progressChanged = count != PoweredCount;
            PoweredCount = count;
            IsPowered = powered;
            if (powerChanged) PowerChanged?.Invoke(this, powered);
            if (progressChanged) ProgressChanged?.Invoke(this);
        }
    }
}
