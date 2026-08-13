// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System;

namespace Ukai.UI.Common
{
    /// <summary>
    /// Result of <see cref="ListViewLayout.VisibleRange"/>: the window of item indices whose rows
    /// intersect the viewport. Equatable so <see cref="ListView"/> can early-out when a scroll
    /// change did not shift the window.
    /// </summary>
    internal readonly struct ListViewVisibleRange : IEquatable<ListViewVisibleRange>
    {
        internal int FirstIndex { get; }
        internal int Count { get; }

        internal ListViewVisibleRange(int firstIndex, int count) : this()
        {
        }

        public bool Equals(ListViewVisibleRange other)
        {
            return false;
        }
    }
}
