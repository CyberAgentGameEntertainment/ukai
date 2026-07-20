// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Collections.Generic;
using VYaml.Serialization;

namespace Ukai.Internals.Serialization
{
    /// <summary>
    /// Builds the <see cref="YamlSerializerOptions"/> shared by <see cref="Config"/> and
    /// <see cref="MetadataYamlSerializer"/>.
    /// </summary>
    internal static class SerializerOptionsFactory
    {
        internal static IReadOnlyList<Type> DefaultReplayableTypes { get; } = null!;

        internal static YamlSerializerOptions Create(IReadOnlyList<Type> replayableTypes) => null!;
    }
}
