// --------------------------------------------------------------
// Copyright 2026 CyberAgent, Inc.
// --------------------------------------------------------------

#nullable enable

using System.IO;

namespace Ukai.Internals
{
    internal static class CapturedDataStore
    {
        internal static void Delete(Config config)
        {
            if (File.Exists(config.MetadataPath))
            {
                File.Delete(config.MetadataPath);
            }

            if (Directory.Exists(config.ScreenshotDirectory))
            {
                Directory.Delete(config.ScreenshotDirectory, true);
            }

            File.Delete(config.FilePath);
        }
    }
}
