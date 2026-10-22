// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Ukai.Internals.Serialization;
using Ukai.ReplayableActions;
using Ukai.ReplayableActions.Objects;
using UnityEditor;
using UnityEngine;
using VYaml.Annotations;
using VYaml.Serialization;

namespace Ukai.Editor.ReplayableActions
{
    /// <summary>
    /// Validates every concrete <see cref="ReplayableAction"/> found in the project, including custom actions
    /// of the game title when the package tests are enabled.
    /// </summary>
    [TestFixture]
    public class ReplayableActionTest
    {
        // A hand-written [TestCase] list per action would silently drop coverage for a newly added action or member.
        private static readonly Type[] s_actionTypes = TypeCache.GetTypesDerivedFrom<ReplayableAction>()
            .Where(type => !type.IsAbstract && type.IsDefined(typeof(YamlObjectAttribute), false))
            .ToArray();

        private static IEnumerable<TestCaseData> SerializedMembers =>
            from type in s_actionTypes
            from property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            where property.CanRead && property.SetMethod is { IsPublic: true } && !IsYamlIgnored(property)
            select new TestCaseData(type, property.Name).SetName($"{{m}}({type.Name},{property.Name})");

        private static IEnumerable<TestCaseData> IgnoredMembers =>
            from type in s_actionTypes
            from property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            where IsYamlIgnored(property)
            select new TestCaseData(type, property.Name).SetName($"{{m}}({type.Name},{property.Name})");

        private static bool IsYamlIgnored(PropertyInfo property) =>
            Attribute.IsDefined(property, typeof(YamlIgnoreAttribute));

        private static YamlSerializerOptions CreateOptions() =>
            SerializerOptionsFactory.Create(SerializerOptionsFactory.DefaultReplayableTypes
                .Concat(s_actionTypes)
                .Distinct()
                .ToList());

        private static ReplayableAction CreateAction(Type actionType)
        {
            var constructors = actionType.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic |
                                                          BindingFlags.Instance);
            var constructor = constructors.FirstOrDefault(c => c.IsDefined(typeof(YamlConstructorAttribute), false))
                              ?? constructors.First(c => c.GetParameters().Length == 0);
            var args = constructor.GetParameters()
                .Select(p => p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null)
                .ToArray();
            return (ReplayableAction)constructor.Invoke(args);
        }

        // Floating-point values are exact in binary so that the YAML text does not round them.
        private static readonly Dictionary<Type, object> s_nonDefaultValues = new()
        {
            { typeof(int), 7 },
            { typeof(uint), 7u },
            { typeof(float), 0.5f },
            { typeof(double), 0.5d },
            { typeof(bool), true },
            { typeof(string), "value" },
            { typeof(Vector2), new Vector2(1.5f, 2.5f) },
            { typeof(Vector3), new Vector3(1.5f, 2.5f, 3.5f) },
            { typeof(Quaternion), new Quaternion(0.5f, 0.5f, 0.5f, 0.5f) },
            { typeof(DateTime), new DateTime(2026, 1, 2, 3, 4, 5) },
            { typeof(IReplayableObject), new ReplayableObject("Name", "/Path/Name") },
        };

        private static object CreateNonDefaultValue(Type type)
        {
            var underlyingType = Nullable.GetUnderlyingType(type) ?? type;
            if (underlyingType.IsEnum)
            {
                var defaultValue = Activator.CreateInstance(underlyingType);
                return Enum.GetValues(underlyingType).Cast<object>().First(v => !v.Equals(defaultValue));
            }

            if (s_nonDefaultValues.TryGetValue(underlyingType, out var value))
            {
                return value;
            }

            throw new NotSupportedException(
                $"No non-default value for member type {type.FullName}. Add it to {nameof(s_nonDefaultValues)}.");
        }

        [TestCaseSource(nameof(SerializedMembers))]
        [Category("Acceptance")]
        [Category("Internal")]
        public void RoundTrip_SerializedMemberSetToNonDefaultValue_MemberIsRestored(Type actionType, string member)
        {
            var property = actionType.GetProperty(member, BindingFlags.Public | BindingFlags.Instance)!;
            var expected = CreateNonDefaultValue(property.PropertyType);
            var action = CreateAction(actionType);
            property.SetValue(action, expected);
            var options = CreateOptions();

            // Without the explicit type argument, the concrete type is inferred and bypasses the polymorphic formatter.
            var yaml = YamlSerializer.SerializeToString<ReplayableAction>(action, options);
            var actual = YamlSerializer.Deserialize<ReplayableAction>(System.Text.Encoding.UTF8.GetBytes(yaml),
                options);

            Assert.That(actual, Is.TypeOf(actionType));
            Assert.That(property.GetValue(actual), Is.EqualTo(expected), yaml);
        }

        // Temporary: verifies VYaml honors [YamlIgnore] on members declared in the abstract base classes.
        // Delete after the verification.
        [TestCaseSource(nameof(IgnoredMembers))]
        [Category("Internal")]
        public void SerializeToString_AnyAction_EmitsNoIgnoredMemberKey(Type actionType, string member)
        {
            var action = CreateAction(actionType);
            var key = char.ToLowerInvariant(member[0]) + member.Substring(1);

            var actual = YamlSerializer.SerializeToString<ReplayableAction>(action, CreateOptions());

            Assert.That(Regex.IsMatch(actual, $"(?m)^{key}:"), Is.False, actual);
        }
    }
}
