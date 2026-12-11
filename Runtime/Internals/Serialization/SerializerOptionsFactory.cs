// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using Ukai.Datastore;
using Ukai.ReplayableActions;
using Ukai.ReplayableActions.Objects;
using VYaml.Annotations;
using VYaml.Serialization;

namespace Ukai.Internals.Serialization
{
    /// <summary>
    /// Builds the <see cref="YamlSerializerOptions"/> shared by <see cref="Config"/> and
    /// <see cref="Ukai.Datastore.MetadataYamlSerializer"/>.
    /// </summary>
    internal static class SerializerOptionsFactory
    {
        internal static IReadOnlyList<Type> DefaultReplayableTypes { get; } = new List<Type>
        {
            // built-in actions
            typeof(ClickAction),
            typeof(ClickAndHoldAction),
            typeof(DragAction),
            typeof(InitializeAction),
            typeof(MoveAction),
            typeof(NoteAction),
            typeof(SceneActivatedAction),
            typeof(SceneLoadedAction),
            typeof(SwipeAction),
            typeof(TextInputAction),
            typeof(ToggleAction),
            typeof(TransformAction),
            typeof(VerifyActiveSceneAction),
            typeof(VerifyTextAction),

            // built-in objects
            typeof(ReplayableButton),
            typeof(ReplayableObject),
            typeof(ReplayableToggle),

            // metadata of capture data
            typeof(Metadata),
        };

        internal static YamlSerializerOptions Create(IReadOnlyList<Type> replayableTypes)
        {
            var tagToType = new Dictionary<string, Type>(replayableTypes.Count);
            foreach (var type in replayableTypes)
                tagToType["!" + type.Name] = type;

            var actionFmt = new PolymorphicUnionFormatter<ReplayableAction>(tagToType);
            var objectFmt = new PolymorphicUnionFormatter<IReplayableObject>(tagToType);
            var resolver = CompositeResolver.Create(new IYamlFormatterResolver[]
            {
                new UkaiResolver(actionFmt, objectFmt),
                UnityResolver.Instance,
                StandardResolver.Instance,
            });

            return new YamlSerializerOptions
            {
                Resolver = resolver,
                NamingConvention = NamingConvention.LowerCamelCase,
            };
        }
    }
}
