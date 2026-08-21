// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;
using System.Globalization;
using UnityEngine;
using VYaml.Serialization;

namespace Ukai.Internals.Serialization
{
    internal interface ILegacyVectorScalarParser
    {
        Vector2 ParseVector2(string raw);
        Vector3 ParseVector3(string raw);
        Quaternion ParseQuaternion(string raw);
    }

    internal sealed class DefaultLegacyVectorScalarParser : ILegacyVectorScalarParser
    {
        public static readonly DefaultLegacyVectorScalarParser Instance = new();

        private DefaultLegacyVectorScalarParser() { }

        public Vector2 ParseVector2(string raw)
        {
            Span<float> buf = stackalloc float[4];
            if (!LegacyVectorScalarParser.TryParseFloats(raw.AsSpan(), buf, out var count) || count != 2)
                throw new YamlSerializerException(
                    $"Cannot parse '{raw}' as Vector2: expected 2 float elements in '[x, y]' format.");
            return new Vector2(buf[0], buf[1]);
        }

        public Vector3 ParseVector3(string raw)
        {
            Span<float> buf = stackalloc float[4];
            if (!LegacyVectorScalarParser.TryParseFloats(raw.AsSpan(), buf, out var count) || count != 3)
                throw new YamlSerializerException(
                    $"Cannot parse '{raw}' as Vector3: expected 3 float elements in '[x, y, z]' format.");
            return new Vector3(buf[0], buf[1], buf[2]);
        }

        public Quaternion ParseQuaternion(string raw)
        {
            Span<float> buf = stackalloc float[5];
            if (!LegacyVectorScalarParser.TryParseFloats(raw.AsSpan(), buf, out var count) || count != 4)
                throw new YamlSerializerException(
                    $"Cannot parse '{raw}' as Quaternion: expected 4 float elements in '[x, y, z, w]' format.");
            return new Quaternion(buf[0], buf[1], buf[2], buf[3]);
        }
    }

    internal static class LegacyVectorScalarParser
    {
        /// <summary>
        /// Parses a legacy YamlDotNet vector scalar of the form <c>[f, f, ...]</c> into floats.
        /// Returns false if the input is malformed or any token cannot be parsed as a float.
        /// Does not throw. Uses InvariantCulture so locale differences (e.g. ja-JP) do not affect parsing.
        /// </summary>
        internal static bool TryParseFloats(ReadOnlySpan<char> raw, Span<float> destination, out int count)
        {
            count = 0;
            var trimmed = raw.Trim();

            if (trimmed.IsEmpty || trimmed[0] != '[' || trimmed[trimmed.Length - 1] != ']')
                return false;

            var remaining = trimmed.Slice(1, trimmed.Length - 2);

            while (!remaining.IsEmpty)
            {
                if (count >= destination.Length)
                    return false; // More tokens than destination can hold.

                if (!TryConsumeToken(ref remaining, destination, ref count))
                    return false;
            }

            return true;
        }

        private static bool TryConsumeToken(ref ReadOnlySpan<char> remaining, Span<float> destination, ref int count)
        {
            int commaIndex = remaining.IndexOf(',');
            ReadOnlySpan<char> token;
            if (commaIndex < 0)
            {
                token = remaining.Trim();
                remaining = ReadOnlySpan<char>.Empty;
            }
            else
            {
                token = remaining.Slice(0, commaIndex).Trim();
                remaining = remaining.Slice(commaIndex + 1);
            }

            if (token.IsEmpty)
                return false;

            if (!float.TryParse(token.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
                return false;

            destination[count++] = value;
            return true;
        }
    }
}
