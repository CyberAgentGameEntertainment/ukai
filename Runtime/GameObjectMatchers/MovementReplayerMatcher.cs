// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.Text;
using Ukai.Components;
using TestHelper.UI.GameObjectMatchers;
using UnityEngine;

namespace Ukai.GameObjectMatchers
{
    /// <summary>
    /// <see cref="GameObject"/> matcher that has <see cref="MovementReplayer"/> excludes <see cref="Rabbit"/>.
    /// </summary>
    internal class MovementReplayerMatcher : IGameObjectMatcher
    {
        /// <inheritdoc/>
        public override string ToString()
        {
            var builder = new StringBuilder($"type=MovementReplayer excluding Rabbit");
            return builder.ToString();
        }

        /// <inheritdoc/>
        public bool IsMatch(GameObject gameObject)
        {
            if (!gameObject.TryGetComponent(typeof(MovementReplayer), out var movementReplayer))
            {
                return false;
            }

            return movementReplayer is not Rabbit;
        }
    }
}
