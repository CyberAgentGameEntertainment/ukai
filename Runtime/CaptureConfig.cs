// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

using System;
using System.IO;
using Ukai.UI;
using TestHelper.UI.ScreenshotFilenameStrategies;
using UnityEngine;

namespace Ukai
{
    /// <summary>
    /// Capture configurations.
    /// </summary>
    /// <seealso cref="CaptureController"/>
    /// <seealso cref="CaptureDialog"/>
    public class CaptureConfig : Config
    {
        private const string ScreenshotPrefix = "Capture";

        /// <summary>
        /// Capture data file path to output.
        /// Default is <see cref="Application.persistentDataPath"/> + "/Ukai/MyDevice/" + created timestamp + ".yaml".
        /// </summary>
        /// <remarks>
        /// This property can not set on <see cref="CaptureDialog"/>.
        /// </remarks>
        public string OutputPath
        {
            get => _filePath;
            set => _filePath = value;
        }

        /// <summary>
        /// Take screenshot for each action.
        /// </summary>
        /// <remarks>
        /// This property is for the background channel, so it is not displayed in the <c>CaptureDialog</c>.
        /// </remarks>
        public bool TakeScreenshot { get; set; } = true;

        /// <summary>
        /// Save screenshot scale factor (percent).
        /// </summary>
        public int ScreenshotScalePercent { get; set; } = 100;

        /// <summary>
        /// Show the <see cref="CapturingWindow"/> during capture.
        /// </summary>
        /// <remarks>
        /// This property is for the background channel, so it is not displayed in the <c>CaptureDialog</c>.
        /// </remarks>
        public bool ShowCapturingWindow { get; set; } = true;

        /// <summary>
        /// Show the <see cref="MetadataDialog"/> for metadata inputs and uploads after capture.
        /// </summary>
        /// <remarks>
        /// This property is for the background channel, so it is not displayed in the <c>CaptureDialog</c>.
        /// </remarks>
        public bool ShowMetadataDialog { get; set; } = true;

        /// <summary>
        /// Channel identifier for multichannel capture.
        /// Each channel writes to an independent file. Default is 0.
        /// </summary>
        /// <remarks>
        /// This property is for the background channel, so it is not displayed in the <c>CaptureDialog</c>.
        /// </remarks>
        public int Channel { get; set; }

        internal string OutputDirectory => Path.GetDirectoryName(OutputPath);

        internal readonly IScreenshotFilenameStrategy ScreenshotFilenameStrategy =
            new CounterBasedStrategy(ScreenshotPrefix);

        /// <summary>
        /// Default constructor.
        /// </summary>
        public CaptureConfig()
        {
            _filePath = Path.Combine(YamlDirectory, $"{DateTime.Now:yyyyMMddHHmmssfff}{YamlExtension}");
        }
    }
}
