using System;
using System.Collections.Generic;

namespace PurplePen
{
    using PurplePen.Graphics2D;

    // The preview of a request: its pages as they go out (PrintAndExportRunner.CreatePreview). The caller disposes it when no view shows it
    // any more. A page whose drawing goes on then ends it safely.
    public sealed class RequestPreview : IDisposable
    {
        private readonly IDisposable recording;

        // pages: the pages, in the order in which they go out.
        // colorConverter: gives the RGB values of the colors of the pages.
        // recording: the recording that has the pages, or null.
        internal RequestPreview(IReadOnlyList<PreviewPage> pages, IColorConverter colorConverter, IDisposable recording = null)
        {
            Pages = pages;
            ColorConverter = colorConverter;
            this.recording = recording;
        }

        // Make the preview of a request that has no pages because of an error.
        // error: the error.
        internal RequestPreview(Exception error)
        {
            Pages = Array.Empty<PreviewPage>();
            Error = error;
        }

        // The pages, in the order in which they go out.
        public IReadOnlyList<PreviewPage> Pages { get; }

        // Gives the RGB values of the colors of the pages, which are those of the output.
        public IColorConverter ColorConverter { get; }

        // Why there are no pages, or null.
        public Exception Error { get; }

        public void Dispose()
        {
            recording?.Dispose();
        }
    }
}
