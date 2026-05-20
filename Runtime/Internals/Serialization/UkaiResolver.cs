// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using Ukai.ReplayableActions;
using Ukai.ReplayableActions.Objects;
using VYaml.Serialization;

namespace Ukai.Internals.Serialization
{
    internal sealed class UkaiResolver : IYamlFormatterResolver
    {
        private readonly PolymorphicUnionFormatter<IReplayableAction> _actionFormatter;
        private readonly PolymorphicUnionFormatter<IReplayableObject> _objectFormatter;

        public UkaiResolver(
            PolymorphicUnionFormatter<IReplayableAction> actionFormatter,
            PolymorphicUnionFormatter<IReplayableObject> objectFormatter)
        {
            _actionFormatter = actionFormatter;
            _objectFormatter = objectFormatter;
        }

        public IYamlFormatter<T>? GetFormatter<T>()
        {
            if (typeof(T) == typeof(IReplayableAction))
                return (IYamlFormatter<T>)(object)_actionFormatter;

            if (typeof(T) == typeof(IReplayableObject))
                return (IYamlFormatter<T>)(object)_objectFormatter;

            return null;
        }
    }
}
