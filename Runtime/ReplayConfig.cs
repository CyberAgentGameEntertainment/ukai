// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.Collections.Generic;
using Ukai.Components;
using Ukai.UI;
using Ukai.Visualizers;
using TestHelper.UI;
using TestHelper.UI.Strategies;
using TestHelper.UI.Visualizers;
using UnityEngine;

namespace Ukai
{
    /// <summary>
    /// Replay configurations.
    /// </summary>
    /// <seealso cref="ReplayController"/>
    /// <seealso cref="ReplayDialog"/>
    public class ReplayConfig : Config
    {
        /// <summary>
        /// Directory path of YAML files.
        /// Default is <see cref="Application.persistentDataPath"/> + "/Ukai/MyDevice/".
        /// </summary>
        /// <remarks>
        /// This property can not set on <see cref="ReplayDialog"/>.
        /// </remarks>
        public string DirectoryPath { get; set; } = YamlDirectory;

        /// <summary>
        /// YAML file path to replay.
        /// </summary>
        public string FilePath
        {
            get => _filePath;
            set => _filePath = value;
        }

        /// <summary>
        /// Action delay mode.
        /// </summary>
        public DelayMode DelayMode { get; set; } = DelayMode.NoDelay;

        /// <summary>
        /// Timeout polling in <see cref="GameObjectFinder"/>.
        /// </summary>
        public float TimeoutSeconds { get; set; } = 10.0f;

        /// <summary>
        /// Output log <c>Exception</c> occurs if true.
        /// This property only has effect when <see cref="ShowActionSequenceWindow"/> is enabled.
        /// </summary>
        public bool LogException { get; set; }

        /// <summary>
        /// Output verbose log in <see cref="GameObjectFinder"/> if true.
        /// </summary>
        public bool Verbose { get; set; }

        /// <summary>
        /// Show visual indicators in <see cref="GameObjectFinder"/> if true.
        /// </summary>
        public bool Visualiser { get; set; }

        /// <summary>
        /// Fast-replay the early <see cref="FastReplayPercent"/>% <see cref="FastReplayTimeScale"/>x speed if true.
        /// </summary>
        public bool FastReplay { get; set; }

        /// <summary>
        /// Fast-replay period percentage.
        /// </summary>
        public int FastReplayPercent { get; set; } = 90;

        /// <summary>
        /// Fast-replay action count calculated from <see cref="FastReplayPercent"/>.
        /// </summary>
        internal int FastReplayActionCount { get; set; }

        /// <summary>
        /// Fast-replay timescale, set to <see cref="Time.timeScale"/>.
        /// </summary>
        public int FastReplayTimeScale { get; set; } = 2;

        /// <summary>
        /// Game-title oriented custom properties.
        /// <list type="bullet">
        ///   <item>key (string): Display label of property. </item>
        ///   <item>value (Type, object): Type and default-value of property. Supported types are <c>bool</c> and <c>string</c>.</item>
        /// </list>
        /// </summary>
        public Dictionary<string, (Type, object)> CustomProperties { get; set; } = new();

        /// <summary>
        /// Verbose logger used in <c>ReplayableAction</c>, <c>GameObjectFinder</c>, and <c>Operator</c> instance.
        /// If omitted, uses <see cref="Debug.unityLogger"/>.
        /// </summary>
        public ILogger Logger { get; set; }

        /// <summary>
        /// Take screenshot in replay operation set if you need.
        /// </summary>
        public ScreenshotOptions ScreenshotOptions { get; set; } = null;

        /// <summary>
        /// Show the <see cref="ActionSequenceWindow"/> during replay.
        /// </summary>
        /// <remarks>
        /// This property is for the automated run, so it is not displayed in the <c>ReplayDialog</c>.
        /// </remarks>
        public bool ShowActionSequenceWindow { get; set; } = true;

        /// <summary>
        /// Number of actions to read forward and displaying icons in <see cref="ActionSequenceWindow"/>.
        /// </summary>
        public int ReadForwardQueueSize { get; set; } = 6;

        /// <summary>
        /// Function to return game-title specific custom action icon.
        /// Icons are displayed in <see cref="ActionSequenceWindow"/>.
        /// <p/>
        /// Parameters:
        /// <list type="bullet">
        ///   <item>string: Primary key that name of action class or structure.</item>
        ///   <item>string: Secondary key, e.g., name of operation target <c>GameObject</c>, can be null.</item>
        /// </list>
        /// <p/>
        /// Returns: Action icon <c>GameObject</c>. If returns null, default icon will be used.
        /// </summary>
        public Func<string, string, GameObject> GetCustomIcon { get; set; } = (_, _) => null;

        #region GameObjectFinder strategies

        /// <summary>
        /// Function used in <see cref="GameObjectFinder"/> instance.
        /// If omitted, uses <see cref="DefaultScreenPointStrategy.GetScreenPoint"/>.
        /// </summary>
        public Func<GameObject, Vector2> FinderGetScreenPoint { get; set; }

        /// <summary>
        /// Function used in <see cref="GameObjectFinder"/> instance.
        /// If omitted, uses <see cref="DefaultComponentInteractableStrategy.IsInteractable"/>.
        /// </summary>
        public Func<Component, bool> FinderIsInteractable { get; set; }

        /// <summary>
        /// Visualiser used in <see cref="GameObjectFinder"/> and any <c>Operator</c> instance.
        /// If omitted, uses <see cref="DefaultDebugVisualizer"/>.
        /// </summary>
        public IVisualizer UguiVisualizer { get; set; }

        /// <summary>
        /// Visualizer for <see cref="MovementReplayer"/>.
        /// If omitted, uses <see cref="DebugMovementVisualizer"/>.
        /// </summary>
        public IMovementVisualizer MovementVisualizer { get; set; }

        #endregion
    }
}
