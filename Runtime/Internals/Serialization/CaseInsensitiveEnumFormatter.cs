// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using VYaml.Emitter;
using VYaml.Parser;
using VYaml.Serialization;

namespace Ukai.Internals.Serialization
{
    /// <summary>
    /// Reads enum values case-insensitively to accept both legacy PascalCase output (<c>Start</c>)
    /// and current VYaml lowerCamelCase output (<c>start</c>). Delegates Serialize to VYaml
    /// StandardResolver to preserve the current write format (NamingConvention applied from options).
    /// Does NOT honor <c>[EnumMember]</c> / <c>[DataMember]</c> value attributes on the read side —
    /// register a custom formatter if alias support is needed.
    /// </summary>
    internal sealed class CaseInsensitiveEnumFormatter<T> : IYamlFormatter<T>
        where T : struct, Enum
    {
        private readonly IYamlFormatter<T> _writeDelegate;

        public CaseInsensitiveEnumFormatter(IYamlFormatter<T>? writeDelegate = null)
        {
            // Enum.TryParse(ignoreCase: true) also accepts numeric strings (e.g. "1" -> value 1).
            // Existing data always serializes enum names, so this has no practical impact.
            _writeDelegate = writeDelegate
                             ?? StandardResolver.Instance.GetFormatter<T>()
                             ?? throw new InvalidOperationException(
                                 $"StandardResolver has no formatter for enum '{typeof(T).Name}'.");
        }

        public void Serialize(ref Utf8YamlEmitter emitter, T value, YamlSerializationContext context)
            => _writeDelegate.Serialize(ref emitter, value, context);

        public T Deserialize(ref YamlParser parser, YamlDeserializationContext context)
        {
            var raw = parser.ReadScalarAsString();
            if (raw is null)
                throw new YamlSerializerException($"Cannot deserialize null as enum '{typeof(T).Name}'.");

            if (Enum.TryParse<T>(raw, ignoreCase: true, out var result))
                return result;

            throw new YamlSerializerException(
                $"Cannot parse '{raw}' as enum '{typeof(T).Name}'. Valid values: {string.Join(", ", Enum.GetNames(typeof(T)))}.");
        }
    }
}
