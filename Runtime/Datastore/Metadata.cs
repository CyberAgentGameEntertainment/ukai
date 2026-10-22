#nullable enable

using System.Collections.Generic;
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
        /// User-assigned tags for categorizing this capture. Null or missing means no tags.
        /// </summary>
        /// <remarks>
        /// No property initializer: the VYaml 1.3 source generator emits <c>Tags = default(List&lt;string&gt;)!</c>
        /// for a missing key, which would silently overwrite a <c>= new()</c> initializer.
        /// </remarks>
        public List<string>? Tags { get; set; }

        /// <summary>
        /// Conditions at the start of capture.
        /// </summary>
        /// <remarks>
        /// Coalesces null in the setter rather than relying on a field initializer: the VYaml 1.3 source generator
        /// assigns <c>default(InitializeAction)!</c> for a missing key, which would overwrite the initializer with null.
        /// </remarks>
        public InitializeAction CaptureConditions
        {
            get => _captureConditions;
            // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
            set => _captureConditions = value ?? new InitializeAction();
        }

        private InitializeAction _captureConditions = new();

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
