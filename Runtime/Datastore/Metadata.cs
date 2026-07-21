#nullable enable

using Ukai.ReplayableActions;
using VYaml.Annotations;

namespace Ukai.Datastore
{
    /// <summary>
    /// Metadata for capture data.
    /// </summary>
    [YamlObject]
    public partial class Metadata
    {
        /// <summary>
        /// Title of the capture data.
        /// </summary>
        public string? Title { get; set; }

        /// <summary>
        /// Description of the capture data.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Prompt to describe the expected result or behavior when replayed.
        /// </summary>
        /// <remarks>
        /// In the future, we will replay the captured data as an automated test and pass the final screenshot and this prompt to the LLM for pass/fail evaluation.
        /// </remarks>
        public string? Expected { get; set; }

        /// <summary>
        /// Run as an automated test if true.
        /// </summary>
        public bool RunAsAutomatedTest { get; set; }

        /// <summary>
        /// Conditions at the start of capture.
        /// </summary>
        public InitializeAction CaptureConditions { get; set; }

        /// <summary>
        /// Active scene name at the last of capture.
        /// </summary>
        public string? LastActiveSceneName { get; set; }

        /// <summary>
        /// The path to the screenshot file of the last capture.
        /// Relative path from the <see cref="Config.ScreenshotDirectory"/>.
        /// </summary>
        public string? LastScreenshot { get; set; }

        /// <summary>
        /// Action count of the capture data.
        /// </summary>
        public int ActionCount { get; set; }

        /// <summary>
        /// Duration of the capture in seconds.
        /// </summary>
        public float Duration { get; set; }

        /// <summary>
        /// True if this capture data has been uploaded to the backend at least once.
        /// </summary>
        public bool Uploaded { get; set; }
    }
}
