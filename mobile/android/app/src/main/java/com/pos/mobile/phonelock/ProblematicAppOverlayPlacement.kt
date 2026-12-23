package com.pos.mobile.phonelock

/**
 * Pure placement math for the in-app Rescue / Motivation / Random overlay.
 * Defaults to the left edge so Instagram reel actions on the right stay free.
 */
enum class OverlaySide { LEFT, RIGHT }

object ProblematicAppOverlayPlacement {
    val DEFAULT_SIDE = OverlaySide.LEFT

    fun parseSide(raw: String?): OverlaySide {
        return if (raw.equals("right", ignoreCase = true)) OverlaySide.RIGHT else OverlaySide.LEFT
    }

    fun persistValue(side: OverlaySide): String {
        return if (side == OverlaySide.RIGHT) "right" else "left"
    }

    fun snapSide(overlayCenterX: Int, screenWidth: Int): OverlaySide {
        if (screenWidth <= 0) return DEFAULT_SIDE
        return if (overlayCenterX < screenWidth / 2) OverlaySide.LEFT else OverlaySide.RIGHT
    }

    fun xForSide(
        side: OverlaySide,
        screenWidth: Int,
        overlayWidth: Int,
        insetLeft: Int,
        insetRight: Int,
        edgeGap: Int,
    ): Int {
        val width = overlayWidth.coerceAtLeast(0)
        val maxX = (screenWidth - width - insetRight - edgeGap).coerceAtLeast(0)
        val minX = (insetLeft + edgeGap).coerceIn(0, maxX)
        return if (side == OverlaySide.RIGHT) maxX else minX
    }

    fun clampX(
        x: Int,
        screenWidth: Int,
        overlayWidth: Int,
        insetLeft: Int,
        insetRight: Int,
        edgeGap: Int,
    ): Int {
        val width = overlayWidth.coerceAtLeast(0)
        val maxX = (screenWidth - width - insetRight - edgeGap).coerceAtLeast(0)
        val minX = (insetLeft + edgeGap).coerceIn(0, maxX)
        return x.coerceIn(minX, maxX)
    }

    fun minY(insetTop: Int, edgeGap: Int): Int = (insetTop + edgeGap).coerceAtLeast(0)

    fun maxY(
        screenHeight: Int,
        overlayHeight: Int,
        insetBottom: Int,
        reservedBottom: Int,
        edgeGap: Int,
    ): Int {
        val reserved = insetBottom + reservedBottom + edgeGap
        val max = screenHeight - overlayHeight.coerceAtLeast(0) - reserved
        return max.coerceAtLeast(minY(0, 0))
    }

    fun clampY(
        y: Int,
        screenHeight: Int,
        overlayHeight: Int,
        insetTop: Int,
        insetBottom: Int,
        reservedBottom: Int,
        edgeGap: Int,
    ): Int {
        val min = minY(insetTop, edgeGap)
        val max = maxY(screenHeight, overlayHeight, insetBottom, reservedBottom, edgeGap)
            .coerceAtLeast(min)
        return y.coerceIn(min, max)
    }

    fun defaultY(
        screenHeight: Int,
        overlayHeight: Int,
        insetTop: Int,
        insetBottom: Int,
        reservedBottom: Int,
        edgeGap: Int,
    ): Int {
        val min = minY(insetTop, edgeGap)
        val max = maxY(screenHeight, overlayHeight, insetBottom, reservedBottom, edgeGap)
            .coerceAtLeast(min)
        return min + ((max - min) / 2)
    }
}
