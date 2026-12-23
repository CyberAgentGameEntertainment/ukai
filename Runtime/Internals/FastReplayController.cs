// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using UnityEngine;

namespace Ukai.Internals
{
    internal class FastReplayController
    {
        private readonly int _fasterActionCount;
        private readonly float _fasterTimeScale;
        private readonly float _beforeTimeScale;

        private int _currentActionIndex;

        public FastReplayController(int fasterActionCount, float fasterTimeScale)
        {
            _fasterActionCount = fasterActionCount;
            _fasterTimeScale = fasterTimeScale;
            _beforeTimeScale = Time.timeScale;
            _currentActionIndex = 0;
        }

        /// <summary>
        /// Speed factor for the operations that run on unscaled time, which the time scale does not speed up.
        /// </summary>
        public float UnscaledSpeedFactor { get; private set; } = 1f;

        public void NextAction()
        {
            if (_fasterActionCount <= 0) return;

            _currentActionIndex++;

            if (_currentActionIndex == 1)
            {
                Time.timeScale = _fasterTimeScale;
                UnscaledSpeedFactor = _fasterTimeScale;
                return;
            }

            if (_currentActionIndex > _fasterActionCount)
            {
                Time.timeScale = _beforeTimeScale;
                UnscaledSpeedFactor = 1f;
            }
        }

        public void RevertTimeScale()
        {
            Time.timeScale = _beforeTimeScale;
        }
    }
}
