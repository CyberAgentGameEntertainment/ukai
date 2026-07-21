// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine.Scripting;
using VYaml.Emitter;
using VYaml.Parser;
using VYaml.Serialization;

namespace Ukai.Internals.Serialization
{
    internal sealed class PolymorphicUnionFormatter<TBase> : IYamlFormatter<TBase> where TBase : class
    {
        private interface IConcreteHandler
        {
            void Serialize(ref Utf8YamlEmitter emitter, TBase value, YamlSerializationContext context);
            TBase Deserialize(ref YamlParser parser, YamlDeserializationContext context);
        }

        // Instantiated reflectively via MakeGenericType/Activator.CreateInstance below; not referenced directly.
        // ReSharper disable once ClassNeverInstantiated.Local
        [Preserve]
        private sealed class ConcreteHandler<TConcrete> : IConcreteHandler where TConcrete : TBase
        {
            public void Serialize(ref Utf8YamlEmitter emitter, TBase value, YamlSerializationContext context)
                => context.Serialize(ref emitter, (TConcrete)value);

            public TBase Deserialize(ref YamlParser parser, YamlDeserializationContext context)
                => context.DeserializeWithAlias<TConcrete>(ref parser);
        }

        private readonly Dictionary<Type, string> _typeToTag;
        private readonly Dictionary<Type, IConcreteHandler> _handlers;
        private readonly IReadOnlyDictionary<string, Type> _tagToType;

        public PolymorphicUnionFormatter(IReadOnlyDictionary<string, Type> tagToType)
        {
            _tagToType = tagToType;
            _typeToTag = new Dictionary<Type, string>(tagToType.Count);
            _handlers = new Dictionary<Type, IConcreteHandler>(tagToType.Count);

            // typeof(ConcreteHandler<>) cannot be written directly because ConcreteHandler is a nested
            // type that shares TBase with its outer class, requiring both type params in MakeGenericType.
            var openOuterType = GetType().GetGenericTypeDefinition();
            var openHandlerType = openOuterType.GetNestedType("ConcreteHandler`1", BindingFlags.NonPublic);
            var tBaseType = GetType().GetGenericArguments()[0];

            foreach (var (tag, type) in tagToType)
            {
                if (!typeof(TBase).IsAssignableFrom(type))
                    continue;

                _typeToTag[type] = tag;
                var handlerType = openHandlerType.MakeGenericType(tBaseType, type);
                _handlers[type] = (IConcreteHandler)Activator.CreateInstance(handlerType)!;
            }
        }

        public void Serialize(ref Utf8YamlEmitter emitter, TBase value, YamlSerializationContext context)
        {
            // Note: value is declared non-nullable, but VYaml's generated dispatch code can still pass an
            // actual null when a field of this union type is unset. Use ReferenceEquals instead of `is null`
            // because the nullable-flow analyzer treats `is null` on a non-nullable TBase as always false.
            if (ReferenceEquals(value, null))
            {
                emitter.WriteNull();
                return;
            }

            var concreteType = value.GetType();
            if (!_typeToTag.TryGetValue(concreteType, out var tag) ||
                !_handlers.TryGetValue(concreteType, out var handler))
            {
                throw new YamlSerializerException(
                    $"Type '{concreteType.FullName}' is not registered in the union formatter.");
            }

            emitter.Tag(tag);
            handler.Serialize(ref emitter, value, context);
        }

        public TBase Deserialize(ref YamlParser parser, YamlDeserializationContext context)
        {
            if (parser.IsNullScalar())
            {
                parser.Read();
                return null!;
            }

            if (!parser.TryGetCurrentTag(out var tag))
            {
                throw new YamlSerializerException(parser.CurrentMark, "Cannot find any tag for union type.");
            }

            var tagString = tag.ToString();
            if (!_tagToType.TryGetValue(tagString, out var type) ||
                !_handlers.TryGetValue(type, out var handler))
            {
                throw new YamlSerializerException(parser.CurrentMark, $"Unknown union tag: {tagString}");
            }

            return handler.Deserialize(ref parser, context);
        }
    }
}
