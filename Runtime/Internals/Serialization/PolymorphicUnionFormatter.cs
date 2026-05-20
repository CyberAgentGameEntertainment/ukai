// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Collections.Generic;
using VYaml.Emitter;
using VYaml.Parser;
using VYaml.Serialization;

namespace Ukai.Internals.Serialization
{
    internal sealed class PolymorphicUnionFormatter<TBase> : IYamlFormatter<TBase> where TBase : class
    {
        private readonly IReadOnlyDictionary<string, Type> _tagToType;

        public PolymorphicUnionFormatter(IReadOnlyDictionary<string, Type> tagToType)
        {
            _tagToType = tagToType;
        }

        public void Serialize(ref Utf8YamlEmitter emitter, TBase value, YamlSerializationContext context)
        {
            throw new NotImplementedException();
        }

        public TBase Deserialize(ref YamlParser parser, YamlDeserializationContext context)
        {
            throw new NotImplementedException();
        }
    }
}
