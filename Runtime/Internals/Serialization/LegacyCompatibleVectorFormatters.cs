// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;
using VYaml.Emitter;
using VYaml.Parser;
using VYaml.Serialization;

namespace Ukai.Internals.Serialization
{
    /// <summary>
    /// Reads both legacy YamlDotNet quoted-scalar form (<c>'[x, y]'</c>) and current VYaml
    /// flow-sequence form (<c>[x, y]</c>). Writes flow-sequence form only.
    /// </summary>
    internal sealed class LegacyCompatibleVector2Formatter : IYamlFormatter<Vector2>
    {
        private readonly ILegacyVectorScalarParser _scalarParser;

        public LegacyCompatibleVector2Formatter(ILegacyVectorScalarParser? scalarParser = null)
        {
            _scalarParser = scalarParser ?? DefaultLegacyVectorScalarParser.Instance;
        }

        public void Serialize(ref Utf8YamlEmitter emitter, Vector2 value, YamlSerializationContext context)
            => Vector2Formatter.Instance.Serialize(ref emitter, value, context);

        public Vector2 Deserialize(ref YamlParser parser, YamlDeserializationContext context)
        {
            if (parser.IsNullScalar())
            {
                parser.Read();
                return default;
            }

            if (parser.CurrentEventType == ParseEventType.Scalar)
                return _scalarParser.ParseVector2(parser.ReadScalarAsString()!);

            return Vector2Formatter.Instance.Deserialize(ref parser, context);
        }
    }

    /// <summary>
    /// Reads both legacy YamlDotNet quoted-scalar form (<c>'[x, y, z]'</c>) and current VYaml
    /// flow-sequence form (<c>[x, y, z]</c>). Writes flow-sequence form only.
    /// </summary>
    internal sealed class LegacyCompatibleVector3Formatter : IYamlFormatter<Vector3>
    {
        private readonly ILegacyVectorScalarParser _scalarParser;

        public LegacyCompatibleVector3Formatter(ILegacyVectorScalarParser? scalarParser = null)
        {
            _scalarParser = scalarParser ?? DefaultLegacyVectorScalarParser.Instance;
        }

        public void Serialize(ref Utf8YamlEmitter emitter, Vector3 value, YamlSerializationContext context)
            => Vector3Formatter.Instance.Serialize(ref emitter, value, context);

        public Vector3 Deserialize(ref YamlParser parser, YamlDeserializationContext context)
        {
            if (parser.IsNullScalar())
            {
                parser.Read();
                return default;
            }

            if (parser.CurrentEventType == ParseEventType.Scalar)
                return _scalarParser.ParseVector3(parser.ReadScalarAsString()!);

            return Vector3Formatter.Instance.Deserialize(ref parser, context);
        }
    }

    /// <summary>
    /// Reads both legacy YamlDotNet quoted-scalar form (<c>'[x, y, z, w]'</c>) and current VYaml
    /// flow-sequence form (<c>[x, y, z, w]</c>). Writes flow-sequence form only.
    /// Adds null guard that the VYaml built-in <c>QuaternionFormatter</c> lacks.
    /// </summary>
    internal sealed class LegacyCompatibleQuaternionFormatter : IYamlFormatter<Quaternion>
    {
        private readonly ILegacyVectorScalarParser _scalarParser;

        public LegacyCompatibleQuaternionFormatter(ILegacyVectorScalarParser? scalarParser = null)
        {
            _scalarParser = scalarParser ?? DefaultLegacyVectorScalarParser.Instance;
        }

        public void Serialize(ref Utf8YamlEmitter emitter, Quaternion value, YamlSerializationContext context)
            => UnityEngineFormatters.QuaternionFormatter.Instance.Serialize(ref emitter, value, context);

        public Quaternion Deserialize(ref YamlParser parser, YamlDeserializationContext context)
        {
            if (parser.IsNullScalar())
            {
                parser.Read();
                return default;
            }

            if (parser.CurrentEventType == ParseEventType.Scalar)
                return _scalarParser.ParseQuaternion(parser.ReadScalarAsString()!);

            return UnityEngineFormatters.QuaternionFormatter.Instance.Deserialize(ref parser, context);
        }
    }
}
