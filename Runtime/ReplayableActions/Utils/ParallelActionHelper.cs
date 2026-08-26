// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

namespace Ukai.ReplayableActions.Utils
{
    public static class ParallelActionHelper
    {
        private static int s_nextActionId;

        /// <summary>
        /// Resets the action ID counter to zero.
        /// </summary>
        public static void ResetActionId()
        {
            s_nextActionId = 0;
        }

        /// <summary>
        /// Gets the next unique action ID.
        /// </summary>
        /// <returns></returns>
        public static int GetNextActionId()
        {
            return s_nextActionId++;
        }
    }
}
