// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using Ukai.ReplayableActions;
using Ukai.ReplayableActions.Objects;
using UnityEngine;
using VYaml.Serialization;

namespace Ukai.Internals.Serialization
{
    internal sealed class UkaiResolver : IYamlFormatterResolver
    {
        private readonly PolymorphicUnionFormatter<IReplayableAction> _actionFormatter;
        private readonly PolymorphicUnionFormatter<IReplayableObject> _objectFormatter;
        private readonly IYamlFormatter<Vector2> _vector2Formatter;
        private readonly IYamlFormatter<Vector3> _vector3Formatter;
        private readonly IYamlFormatter<Quaternion> _quaternionFormatter;
        private readonly IEnumFormatterFactory _enumFormatterFactory;

        public UkaiResolver(
            PolymorphicUnionFormatter<IReplayableAction> actionFormatter,
            PolymorphicUnionFormatter<IReplayableObject> objectFormatter,
            IYamlFormatter<Vector2>? vector2Formatter = null,
            IYamlFormatter<Vector3>? vector3Formatter = null,
            IYamlFormatter<Quaternion>? quaternionFormatter = null,
            IEnumFormatterFactory? enumFormatterFactory = null)
        {
            _actionFormatter = actionFormatter;
            _objectFormatter = objectFormatter;
            _vector2Formatter = vector2Formatter ?? new LegacyCompatibleVector2Formatter();
            _vector3Formatter = vector3Formatter ?? new LegacyCompatibleVector3Formatter();
            _quaternionFormatter = quaternionFormatter ?? new LegacyCompatibleQuaternionFormatter();
            _enumFormatterFactory = enumFormatterFactory ?? new DefaultEnumFormatterFactory();
        }

        public IYamlFormatter<T>? GetFormatter<T>()
        {
            if (typeof(T) == typeof(IReplayableAction))
                return (IYamlFormatter<T>)(object)_actionFormatter;

            if (typeof(T) == typeof(IReplayableObject))
                return (IYamlFormatter<T>)(object)_objectFormatter;

            if (typeof(T) == typeof(Vector2))
                return (IYamlFormatter<T>)(object)_vector2Formatter;

            if (typeof(T) == typeof(Vector3))
                return (IYamlFormatter<T>)(object)_vector3Formatter;

            if (typeof(T) == typeof(Quaternion))
                return (IYamlFormatter<T>)(object)_quaternionFormatter;

            // Nullable Vector variants (Vector2?, Vector3?, Quaternion?) are unused in current
            // action types. Add StaticNullableFormatter<T> wrapping here if needed in future.

            if (typeof(T).IsEnum)
                return (IYamlFormatter<T>)_enumFormatterFactory.Create(typeof(T));

            return null;
        }
    }
}
