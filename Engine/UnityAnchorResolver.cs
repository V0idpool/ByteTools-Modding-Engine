#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ByteTools_Modding_Engine.Models;

namespace ByteTools_Modding_Engine.Engine
{
    public sealed class UnityAnchorResolver
    {
        private readonly UnityReflectionEngine _reflection;

        public bool IsReady => _reflection.IsReady;

        public string Summary
        {
            get
            {
                if (!_reflection.IsReady) return string.Empty;
                return _reflection.Layout.StatusMessage;
            }
        }

        public UnityAnchorResolver(UnityReflectionEngine reflection)
        {
            _reflection = reflection;
        }

        public void Reset()
        {
            _reflection.Reset();
        }

        public Task<bool> DiscoverAsync(Action<string, int>? reportStatus = null, CancellationToken ct = default)
        {
            return _reflection.InitializeAsync(reportStatus, ct);
        }

        public bool TryResolveAnchor(string anchorKey, out ulong address)
        {
            return _reflection.TryResolveAnchor(anchorKey, out address);
        }

        public List<LiveAnchor> GetLiveAnchors(int maxAnchors = 32)
        {
            return _reflection.GetLiveAnchors(maxAnchors);
        }
    }
}