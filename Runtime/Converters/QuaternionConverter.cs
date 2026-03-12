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
    public class QuaternionConverter : IYamlTypeConverter
    {
        public bool Accepts(Type type)
        {
            return type == typeof(Quaternion);
        }

        public object ReadYaml(IParser parser, Type type, ObjectDeserializer deserializer)
        {
            var scalar = parser.Consume<Scalar>();
            var value = scalar.Value;

            // "[x, y, z, w]" 形式をパース
            if (value.StartsWith("[") && value.EndsWith("]"))
            {
                var content = value.Substring(1, value.Length - 2);
                var parts = content.Split(',');

                if (parts.Length == 4)
                {
                    var x = float.Parse(parts[0].Trim());
                    var y = float.Parse(parts[1].Trim());
                    var z = float.Parse(parts[2].Trim());
                    var w = float.Parse(parts[3].Trim());
                    return new Quaternion(x, y, z, w);
                }
            }

            throw new YamlException($"Invalid Quaternion format: {value}");
        }

        public void WriteYaml(IEmitter emitter, object value, Type type, ObjectSerializer serializer)
        {
            var quaternion = (Quaternion)value;
            var formatted = $"[{quaternion.x}, {quaternion.y}, {quaternion.z}, {quaternion.w}]";

            emitter.Emit(new Scalar(AnchorName.Empty, TagName.Empty, formatted, ScalarStyle.Plain, true, false));
        }
    }
}
