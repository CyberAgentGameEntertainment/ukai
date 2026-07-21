// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Concurrent;

namespace Ukai.Internals.Serialization
{
    internal interface IEnumFormatterFactory
    {
        /// <summary>
        /// Returns an <c>IYamlFormatter&lt;T&gt;</c> instance for the given enum type.
        /// The caller must guarantee that <paramref name="enumType"/>.IsEnum is true.
        /// </summary>
        object Create(Type enumType);
    }

    /// <summary>
    /// Creates <see cref="CaseInsensitiveEnumFormatter{T}"/> instances via reflection and caches
    /// them per-type. Uses a per-instance cache so the resolver can be replaced in tests without
    /// AppDomain-lifetime state leaking between test runs.
    /// </summary>
    internal sealed class DefaultEnumFormatterFactory : IEnumFormatterFactory
    {
        private readonly ConcurrentDictionary<Type, object> _cache = new();

        public object Create(Type enumType)
            => _cache.GetOrAdd(enumType, static t =>
                // Mono's Activator.CreateInstance(Type) requires a truly parameterless constructor.
                // Pass null explicitly so it binds to CaseInsensitiveEnumFormatter<T>(IYamlFormatter<T> = null).
                Activator.CreateInstance(typeof(CaseInsensitiveEnumFormatter<>).MakeGenericType(t),
                    new object?[] { null })!);
    }
}
