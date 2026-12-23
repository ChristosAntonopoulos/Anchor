package com.pos.mobile.phonelock

import org.junit.Assert.assertEquals
import org.junit.Test

class ProblematicAppOverlayPlacementTest {
    @Test
    fun defaultsToLeftEdge() {
        assertEquals(OverlaySide.LEFT, ProblematicAppOverlayPlacement.DEFAULT_SIDE)
        assertEquals(OverlaySide.LEFT, ProblematicAppOverlayPlacement.parseSide(null))
        assertEquals(OverlaySide.LEFT, ProblematicAppOverlayPlacement.parseSide(""))
        assertEquals(OverlaySide.RIGHT, ProblematicAppOverlayPlacement.parseSide("right"))
        assertEquals("left", ProblematicAppOverlayPlacement.persistValue(OverlaySide.LEFT))
        assertEquals("right", ProblematicAppOverlayPlacement.persistValue(OverlaySide.RIGHT))
    }

    @Test
    fun snapsToNearestSide() {
        assertEquals(OverlaySide.LEFT, ProblematicAppOverlayPlacement.snapSide(40, 1080))
        assertEquals(OverlaySide.RIGHT, ProblematicAppOverlayPlacement.snapSide(900, 1080))
        assertEquals(OverlaySide.LEFT, ProblematicAppOverlayPlacement.snapSide(539, 1080))
        assertEquals(OverlaySide.RIGHT, ProblematicAppOverlayPlacement.snapSide(540, 1080))
    }

    @Test
    fun docksInsideSideInsets() {
        val leftX = ProblematicAppOverlayPlacement.xForSide(
            OverlaySide.LEFT, 1080, 80, 0, 0, 8,
        )
        val rightX = ProblematicAppOverlayPlacement.xForSide(
            OverlaySide.RIGHT, 1080, 80, 0, 0, 8,
        )
        assertEquals(8, leftX)
        assertEquals(1080 - 80 - 8, rightX)
    }

    @Test
    fun keepsStackAboveBottomChrome() {
        val screenHeight = 1920
        val overlayHeight = 240
        val insetTop = 48
        val insetBottom = 48
        val reservedBottom = 72
        val gap = 8
        val min = ProblematicAppOverlayPlacement.minY(insetTop, gap)
        val max = ProblematicAppOverlayPlacement.maxY(
            screenHeight, overlayHeight, insetBottom, reservedBottom, gap,
        )
        assertEquals(56, min)
        assertEquals(1920 - 240 - 48 - 72 - 8, max)

        val centered = ProblematicAppOverlayPlacement.defaultY(
            screenHeight, overlayHeight, insetTop, insetBottom, reservedBottom, gap,
        )
        assertEquals(min + (max - min) / 2, centered)

        assertEquals(min, ProblematicAppOverlayPlacement.clampY(0, screenHeight, overlayHeight, insetTop, insetBottom, reservedBottom, gap))
        assertEquals(max, ProblematicAppOverlayPlacement.clampY(5000, screenHeight, overlayHeight, insetTop, insetBottom, reservedBottom, gap))
        assertEquals(400, ProblematicAppOverlayPlacement.clampY(400, screenHeight, overlayHeight, insetTop, insetBottom, reservedBottom, gap))
    }

    @Test
    fun clampsDraggedXToSafeBand() {
        assertEquals(
            8,
            ProblematicAppOverlayPlacement.clampX(-40, 1080, 80, 0, 0, 8),
        )
        assertEquals(
            992,
            ProblematicAppOverlayPlacement.clampX(4000, 1080, 80, 0, 0, 8),
        )
    }
}
