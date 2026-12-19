namespace timertest.timertestCode.UI;

public enum HudDragMode
{
    None,
    Move,
    ResizeLeft,
    ResizeRight,
    ResizeTop,
    ResizeBottom,
    ResizeTopLeft,
    ResizeTopRight,
    ResizeBottomLeft,
    ResizeBottomRight,
}

public readonly record struct HudPoint(float X, float Y);

public readonly record struct HudResizeResult(float Scale, float X, float Y);

public static class HudLayoutMath
{
    public const float MinScale = 0.75f;
    public const float MaxScale = 1.75f;
    public const float ScreenMargin = 8f;
    public const float ResizeHitSize = 8f;

    public static float ClampScale(float scale)
    {
        return Math.Clamp(scale, MinScale, MaxScale);
    }

    public static HudPoint ClampPosition(
        float x,
        float y,
        float viewportWidth,
        float viewportHeight,
        float scaledWidth,
        float scaledHeight,
        float margin = ScreenMargin)
    {
        float maxX = Math.Max(margin, viewportWidth - scaledWidth - margin);
        float maxY = Math.Max(margin, viewportHeight - scaledHeight - margin);
        return new HudPoint(
            Math.Clamp(x, margin, maxX),
            Math.Clamp(y, margin, maxY));
    }

    public static HudPoint Normalize(
        float x,
        float y,
        float viewportWidth,
        float viewportHeight,
        float scaledWidth,
        float scaledHeight,
        float margin = ScreenMargin)
    {
        HudPoint clamped = ClampPosition(x, y, viewportWidth, viewportHeight, scaledWidth, scaledHeight, margin);
        float spanX = Math.Max(0f, viewportWidth - scaledWidth - margin * 2f);
        float spanY = Math.Max(0f, viewportHeight - scaledHeight - margin * 2f);
        return new HudPoint(
            spanX > 0f ? Math.Clamp((clamped.X - margin) / spanX, 0f, 1f) : 0f,
            spanY > 0f ? Math.Clamp((clamped.Y - margin) / spanY, 0f, 1f) : 0f);
    }

    public static HudPoint Denormalize(
        float normalizedX,
        float normalizedY,
        float viewportWidth,
        float viewportHeight,
        float scaledWidth,
        float scaledHeight,
        float margin = ScreenMargin)
    {
        float spanX = Math.Max(0f, viewportWidth - scaledWidth - margin * 2f);
        float spanY = Math.Max(0f, viewportHeight - scaledHeight - margin * 2f);
        return ClampPosition(
            margin + Math.Clamp(normalizedX, 0f, 1f) * spanX,
            margin + Math.Clamp(normalizedY, 0f, 1f) * spanY,
            viewportWidth,
            viewportHeight,
            scaledWidth,
            scaledHeight,
            margin);
    }

    public static HudPoint Move(
        float startX,
        float startY,
        float deltaX,
        float deltaY,
        float viewportWidth,
        float viewportHeight,
        float scaledWidth,
        float scaledHeight,
        float margin = ScreenMargin)
    {
        return ClampPosition(
            startX + deltaX,
            startY + deltaY,
            viewportWidth,
            viewportHeight,
            scaledWidth,
            scaledHeight,
            margin);
    }

    public static HudDragMode HitTest(
        float localX,
        float localY,
        float logicalWidth,
        float logicalHeight,
        float hitThickness)
    {
        if (localX < 0f || localY < 0f || localX > logicalWidth || localY > logicalHeight)
        {
            return HudDragMode.None;
        }

        float hit = Math.Min(Math.Max(0f, hitThickness), Math.Min(logicalWidth, logicalHeight) / 3f);
        bool left = localX <= hit;
        bool right = localX >= logicalWidth - hit;
        bool top = localY <= hit;
        bool bottom = localY >= logicalHeight - hit;

        if (left && top)
        {
            return HudDragMode.ResizeTopLeft;
        }
        if (right && top)
        {
            return HudDragMode.ResizeTopRight;
        }
        if (left && bottom)
        {
            return HudDragMode.ResizeBottomLeft;
        }
        if (right && bottom)
        {
            return HudDragMode.ResizeBottomRight;
        }
        if (left)
        {
            return HudDragMode.ResizeLeft;
        }
        if (right)
        {
            return HudDragMode.ResizeRight;
        }
        if (top)
        {
            return HudDragMode.ResizeTop;
        }
        if (bottom)
        {
            return HudDragMode.ResizeBottom;
        }
        return HudDragMode.Move;
    }

    public static HudResizeResult Resize(
        HudDragMode mode,
        float startScale,
        float startX,
        float startY,
        float logicalWidth,
        float logicalHeight,
        float deltaX,
        float deltaY,
        float viewportWidth,
        float viewportHeight,
        float margin = ScreenMargin)
    {
        if (!IsResizeMode(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "Expected a resize drag mode.");
        }
        if (logicalWidth <= 0f || logicalHeight <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(logicalWidth), "Logical size must be positive.");
        }

        bool anchorLeft = mode is HudDragMode.ResizeLeft or HudDragMode.ResizeTopLeft or HudDragMode.ResizeBottomLeft;
        bool anchorTop = mode is HudDragMode.ResizeTop or HudDragMode.ResizeTopLeft or HudDragMode.ResizeTopRight;

        float scaleDelta;
        switch (mode)
        {
            case HudDragMode.ResizeLeft:
                scaleDelta = -deltaX / logicalWidth;
                break;
            case HudDragMode.ResizeRight:
                scaleDelta = deltaX / logicalWidth;
                break;
            case HudDragMode.ResizeTop:
                scaleDelta = -deltaY / logicalHeight;
                break;
            case HudDragMode.ResizeBottom:
                scaleDelta = deltaY / logicalHeight;
                break;
            default:
                float xDelta = (anchorLeft ? -deltaX : deltaX) / logicalWidth;
                float yDelta = (anchorTop ? -deltaY : deltaY) / logicalHeight;
                scaleDelta = Math.Abs(xDelta) >= Math.Abs(yDelta) ? xDelta : yDelta;
                break;
        }

        float clampedStartScale = ClampScale(startScale);
        float scale = ClampScale(clampedStartScale + scaleDelta);
        float oldWidth = logicalWidth * clampedStartScale;
        float oldHeight = logicalHeight * clampedStartScale;
        float newWidth = logicalWidth * scale;
        float newHeight = logicalHeight * scale;

        float x = anchorLeft ? startX + oldWidth - newWidth : startX;
        float y = anchorTop ? startY + oldHeight - newHeight : startY;
        HudPoint clamped = ClampPosition(x, y, viewportWidth, viewportHeight, newWidth, newHeight, margin);
        return new HudResizeResult(scale, clamped.X, clamped.Y);
    }

    public static bool IsResizeMode(HudDragMode mode)
    {
        return mode is HudDragMode.ResizeLeft
            or HudDragMode.ResizeRight
            or HudDragMode.ResizeTop
            or HudDragMode.ResizeBottom
            or HudDragMode.ResizeTopLeft
            or HudDragMode.ResizeTopRight
            or HudDragMode.ResizeBottomLeft
            or HudDragMode.ResizeBottomRight;
    }
}
