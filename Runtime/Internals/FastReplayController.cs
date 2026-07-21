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

        public void NextAction()
        {
            _currentActionIndex++;

            if (_currentActionIndex == 1)
            {
                Time.timeScale = _fasterTimeScale;
                return;
            }

            if (_currentActionIndex > _fasterActionCount)
            {
                Time.timeScale = _beforeTimeScale;
            }
        }

        public void RevertTimeScale()
        {
            Time.timeScale = _beforeTimeScale;
        }
    }
}
