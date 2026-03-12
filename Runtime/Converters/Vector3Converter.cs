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
    public class Vector3Converter : IYamlTypeConverter
    {
        public bool Accepts(Type type)
        {
            return type == typeof(Vector3);
        }

        public object ReadYaml(IParser parser, Type type, ObjectDeserializer deserializer)
        {
            var scalar = parser.Consume<Scalar>();
            var value = scalar.Value;

            // "[x, y, z]" 形式をパース
            if (value.StartsWith("[") && value.EndsWith("]"))
            {
                var content = value.Substring(1, value.Length - 2);
                var parts = content.Split(',');

                if (parts.Length == 3)
                {
                    var x = float.Parse(parts[0].Trim());
                    var y = float.Parse(parts[1].Trim());
                    var z = float.Parse(parts[2].Trim());
                    return new Vector3(x, y, z);
                }
            }

            throw new YamlException($"Invalid Vector3 format: {value}");
        }

        public void WriteYaml(IEmitter emitter, object value, Type type, ObjectSerializer serializer)
        {
            var vector = (Vector3)value;
            var formatted = $"[{vector.x}, {vector.y}, {vector.z}]";

            emitter.Emit(new Scalar(AnchorName.Empty, TagName.Empty, formatted, ScalarStyle.Plain, true, false));
        }
    }
}
