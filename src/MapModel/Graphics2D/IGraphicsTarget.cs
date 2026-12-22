using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;
using SizeF = System.Drawing.SizeF;

namespace PurplePen.Graphics2D
{
    public enum TextAlignment { Left, Center, Right }
    public enum VerticalTextAlignment { Top, Center, Bottom }

    public enum BlendMode { Darken }

    [Flags]
    public enum TextEffects { Regular = 0, Bold = 0x1, Italic = 0x2, Underline = 0x4, Strikeout = 0x8}

    // The kinds of the parts of a path. The graphics targets draw the first four. The geometric conversions of a graphics
    // library (IPathGeometry) also give quadratic Bezier curves and conics, as the paths of the library keep them, and a
    // channel that takes such a part writes it or converts it.
    public enum GraphicsPathPartKind { 
        Start,    // 1 point
        Lines,    // n points, n >= 1
        Beziers,   // 3n points n >= 1
        Close,     // 0 points
        Quadratics,     // 2n points, n >= 1: the control point and the end of each quadratic Bezier curve
        Conics      // 2n points, n >= 1, and n weights: the control point and the end of each conic, a rational
                    // quadratic Bezier curve, whose weight below 1 gives an arc of an ellipse exactly
    }

    // A part of a path: a start point, lines, curves of one kind, or the close of a figure.
    public struct GraphicsPathPart
    {
        public readonly GraphicsPathPartKind Kind;
        public readonly PointF[] Points;
        public readonly float[] Weights;    // The weight of each conic of a part of conics, and null for the other kinds.

        // Make a part without weights.
        // kind: the kind of the part.
        // points: the points of the part.
        public GraphicsPathPart(GraphicsPathPartKind kind, PointF[] points)
            : this(kind, points, null)
        {
        }

        // Make a part with the weights of its conics.
        // kind: the kind of the part.
        // points: the points of the part.
        // weights: the weight of each conic, for a part of conics, or null.
        public GraphicsPathPart(GraphicsPathPartKind kind, PointF[] points, float[] weights)
        {
            this.Kind = kind;
            this.Points = points;
            this.Weights = weights;
        }
    }

    public interface ITextFaceMetrics : IDisposable
    {
        float EmHeight { get; }
        float Ascent { get; }
        float Descent { get; }
        float CapHeight { get; }
        float SpaceWidth { get; }
        float RecommendedLineSpacing { get; }
        float GetTextWidth(string text);
        SizeF GetTextSize(string text);
        RectangleF GetTightBoundingBox(PointF startPoint, string text); // Gets a tight bounding box for the text; based on the actual character shapes. So if there are no descenders, the bounding box won't include any space for descenders. 
    }

    public interface ITextMetrics : IDisposable
    {
        ITextFaceMetrics GetTextFaceMetrics(string familyName, float emHeight, TextEffects effects);
        bool TextFaceIsInstalled(string familyName);
    }

    // Represents different formats that bitmaps can be saved/loaded from.
    // Implementations don't necessary support all of these.
    public enum GraphicsBitmapFormat
    {
        None,
        PNG,
        JPEG,
        GIF,
        TIFF,
        BMP,
        WebP,
        Other,
        Unknown
    }
    
    // Encapsulates the ability to read bitmap from file or stream.
    public interface IGraphicsBitmapLoader : IDisposable
    {
        IGraphicsBitmap ReadBitmapFromStream(Stream stream);

        // Create a bitmap. A bitmap that begins with an opaque color can be opaque (IGraphicsBitmap.IsOpaque).
        IGraphicsBitmap CreateEmptyBitmap(int width, int height, System.Drawing.Color? initialColor = null);
    }

    // If an IGraphicsBitmap is locked, it won't be disposed by another thread while locked.
    // e.g., Dispose() will take a lock.
    public interface IGraphicsBitmap : IDisposable
    {
        bool Disposed {get;}
        int PixelWidth { get; }
        int PixelHeight { get; }

        // If true, you must pass true to the copyBits arguement on 
        // GetGraphicsTarget.
        bool MustCopyBitsForGraphicsTarget { get; }

        // Resolution in dots per inch. Defaults to 96 if unknown.
        double HorizontalResolution { get; set; }
        double VerticalResolution { get; set; }

        // Whether the bitmap has no alpha, so that each of its pixels is opaque. False when the backend does not tell, as by
        // default.
        bool IsOpaque
        {
            get { return false; }
        }

        // Get the format this bitmap was loaded from, if read from stream/file.
        // Otherwise, return None. Return Other if format not in the enum, or Unknown
        // if it was read from file but no way to know the format.
        GraphicsBitmapFormat GetOriginalFormat();

        // Get the data this bitmap was decoded from, in the format GetOriginalFormat gives, for a writer to write as it
        // is: encoding the pixels anew changes the data of a lossy format such as JPEG, and need not give the same bytes
        // on every machine. Returns null when the bitmap keeps no such data: when it was not decoded from data, when its
        // pixels have been drawn on since, or when its backend keeps none, as by default. The caller must not change the
        // data.
        byte[] GetOriginalData()
        {
            return null;
        }

        // Get a single pixel. This is probably not that fast, so don't use repeatedly
        // too much in performance critical code.
        System.Drawing.Color GetPixel(int x, int y);

        IGraphicsBitmap Crop(int x, int y, int width, int height);
        bool WriteToStream(GraphicsBitmapFormat format, Stream stream, int quality);

        // Copy the red, green and blue of the pixels of a row into rgb, three bytes to a pixel, as GetPixel gives them.
        // A backend that keeps its pixels in memory copies them faster than GetPixel gives them.
        void CopyRowRgb(int y, byte[] rgb)
        {
            for (int x = 0; x < PixelWidth; ++x) {
                System.Drawing.Color color = GetPixel(x, y);
                rgb[3 * x] = color.R;
                rgb[3 * x + 1] = color.G;
                rgb[3 * x + 2] = color.B;
            }
        }

        // Set the pixels of a row to opaque colors from their red, green and blue, three bytes to a pixel, as CopyRowRgb
        // copies them. Only a backend that keeps its pixels in memory supports it.
        void SetRowRgb(int y, byte[] rgb)
        {
            throw new NotSupportedException();
        }

        // If copyBits is false, the graphics target will draw directly to the existing bitmap. If copyBits is true,
        // the existing bitmap will be copied and the graphics target will draw to the copy. The existing bitmap will
        // not be changed, and the only way to get access to the copy is by calling FinishBitmap() on the graphics target. 
        // If MustCopyBitsForGraphicsTarget is true, then copyBits must be true (otherwise an ArgumentException is thrown).
        IBitmapGraphicsTarget GetGraphicsTarget(bool copyBits, IColorConverter colorConverter = null);
    }

    public interface IBitmapGraphicsTargetProvider: IDisposable
    {
        IBitmapGraphicsTarget CreateBitmapGraphicsTarget(int width, int height, CmykColor initialColor, IColorConverter colorConverter);
    }

    public interface IGraphicsTarget : IDisposable
    {
        // Get/set the intensity. Note that setting the intensity will cause
        // all brushes and pens to be destroyed.
        float Intensity { get; set; }

        // Prepend a transform to the graphics drawing target.
        void PushTransform(Matrix matrix);
        void PopTransform();

        // Set a clip on the graphics drawing target.
        void PushClip(object pathKey);
        void PushClip(RectangleF rectangle);
        void PushClip(RectangleF[] rectangles);
        void PushClip(List<GraphicsPathPart> parts, AreaFillMode windingMode);
        void PopClip();

        // Set aliasing mode
        void PushAntiAliasing(bool antiAlias);
        void PopAntiAliasing();

        // Set blending mode.
        bool PushBlending(BlendMode blendMode);

        void PopBlending();

        // Create paths.
        void CreatePath(object key, List<GraphicsPathPart> parts, AreaFillMode windingMode);

        // Create brushes and pens
        void CreateSolidBrush(object key, CmykColor color);
        bool SupportsPatternBrushes { get; }
        IBrushTarget CreatePatternBrush(SizeF size, float angle, int bitmapWidth, int bitmapHeight);
        void CreatePen(object key, object brushKey, float width, LineCapMode caps, LineJoinMode join, float miterLimit);
        void CreatePen(object key, CmykColor color, float width, LineCapMode caps, LineJoinMode join, float miterLimit);

        // Create font
        void CreateFont(object key, string familyName, float emHeight, TextEffects effects);

        // Determine if objects exist.
        bool HasPath(object pathKey);
        bool HasBrush(object brushKey);
        bool HasPen(object penKey);
        bool HasFont(object fontKey);

        // Draw an line with a pen.
        void DrawLine(object penKey, PointF start, PointF finish);

        // Draw an arc with a pen.
        void DrawArc(object penKey, PointF center, float radius, float startAngle, float sweepAngle);

        // Draw an ellipse with a pen.
        void DrawEllipse(object penKey, PointF center, float radiusX, float radiusY);

        // Fill an ellipse with a pen.
        void FillEllipse(object brushKey, PointF center, float radiusX, float radiusY);

        // Draw a rectangle with a pen.
        void DrawRectangle(object penKey, RectangleF rect);

        // Fill a rectangle with a brush.
        void FillRectangle(object brushKey, RectangleF rect);

        // Draw a polygon with a pen
        void DrawPolygon(object penKey, PointF[] pts);

        // Fill a polygon with a brush
        void DrawPolyline(object penKey, PointF[] pts);

        // Fill a polygon with a brush
        void FillPolygon(object brushKey, PointF[] pts, AreaFillMode windingMode);

        // Draw a path with a pen.
        void DrawPath(object penKey, object pathKey);
        void DrawPath(object penKey, List<GraphicsPathPart> parts);

        // Fill a path with a brush.
        void FillPath(object brushKey, object pathKey);
        void FillPath(object brushKey, List<GraphicsPathPart> parts, AreaFillMode windingMode);

        // Draw text with upper-left corner of text at the given locations.
        void DrawText(string text, object fontKey, object brushKey, PointF upperLeft);

        // Draw text outline with upper-left corner of text at the given locations.
        void DrawTextOutline(string text, object fontKey, object penKey, PointF upperLeft);

        // Draw a bitmap. minResolution how big in paper coords a pixel in the destination is. Used to set scaling for large bitmaps.
        void DrawBitmap(IGraphicsBitmap bm, RectangleF rectangle, BitmapScaling scalingMode);

        // Draw part of a bitmap
        // minResolution how big in paper coords a pixel in the destination is. Used to set scaling for large bitmaps.
        void DrawBitmapPart(IGraphicsBitmap bm, int x, int y, int width, int height, RectangleF rectange, BitmapScaling scalingMode);
    }

    public enum BitmapScaling { NearestNeighbor, MediumQuality, HighQuality }

    public interface IBrushTarget : IGraphicsTarget
    {
        void FinishBrush(object brushKey);
    }

    public interface IBitmapGraphicsTarget: IGraphicsTarget
    {
        int PixelWidth {get;}
        int PixelHeight {get;}
        IGraphicsBitmap FinishBitmap();
    }

    public interface IColorConverter
    {
        System.Drawing.Color ToColor(CmykColor cmykColor);
    }   

    public interface IFontLoader
    {
        bool FontFamilyIsInstalled(string familyName);

        // Determine if a font variant is installed. If ignorePrivateFonts is true, then only system fonts are considered.
        // If ignorePrivateFonts is false, then fonts registered with AddFontFile are also considered.
        bool FontVariantIsInstalled(string familyName, TextEffects textEffects, bool ignorePrivateFonts);
        void AddFontFile(string familyName, TextEffects textEffects, string fontFilePath);

        // Returns an array of all available font family names, combining both
        // private registered fonts and system fonts. 
        string[] GetFontFamilies();
    }
}
