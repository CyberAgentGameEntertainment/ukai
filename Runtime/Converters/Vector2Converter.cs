// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using UnityEngine;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;

namespace Ukai.Converters
{
    /// <summary>
    /// YamlDotNet向けの <see cref="Vector2"/> コンバーター.
    /// </summary>
    public class Vector2Converter : IYamlTypeConverter
    {
        public bool Accepts(Type type)
        {
            return type == typeof(Vector2);
        }

        public object ReadYaml(IParser parser, Type type, ObjectDeserializer deserializer)
        {
            var scalar = parser.Consume<Scalar>();
            var value = scalar.Value;

            // "[x, y]" 形式をパース
            if (value.StartsWith("[") && value.EndsWith("]"))
            {
                var content = value.Substring(1, value.Length - 2);
                var parts = content.Split(',');

                if (parts.Length == 2)
                {
                    var x = float.Parse(parts[0].Trim());
                    var y = float.Parse(parts[1].Trim());
                    return new Vector2(x, y);
                }
            }

            throw new YamlException($"Invalid Vector2 format: {value}");
        }

        public void WriteYaml(IEmitter emitter, object value, Type type, ObjectSerializer serializer)
        {
            var vector = (Vector2)value;
            var formatted = $"[{vector.x}, {vector.y}]";

            emitter.Emit(new Scalar(AnchorName.Empty, TagName.Empty, formatted, ScalarStyle.Plain, true, false));
        }
    }
}
