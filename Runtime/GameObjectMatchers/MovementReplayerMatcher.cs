// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Text;
using TestHelper.UI.GameObjectMatchers;
using Ukai.Components;
using UnityEngine;

namespace Ukai.GameObjectMatchers
{
    /// <summary>
    /// <see cref="GameObject"/> matcher that has <see cref="MovementReplayer"/> excludes <see cref="Rabbit"/>.
    /// </summary>
    internal class MovementReplayerMatcher : IGameObjectMatcher
    {
        /// <inheritdoc/>
        public Type ComponentType { get; } = typeof(MovementReplayer);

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
