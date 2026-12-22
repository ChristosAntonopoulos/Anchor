package com.pos.mobile.phonelock

import android.view.accessibility.AccessibilityNodeInfo

object AccessibilityTree {
    fun collectText(root: AccessibilityNodeInfo?, limit: Int = 80): String {
        if (root == null) return ""
        val parts = ArrayList<String>(limit)
        walk(root, parts, limit)
        return parts.joinToString(" ")
    }

    fun findByViewId(root: AccessibilityNodeInfo?, viewId: String): AccessibilityNodeInfo? {
        if (root == null) return null
        val hits = root.findAccessibilityNodeInfosByViewId(viewId)
        return hits?.firstOrNull()
    }

    fun firstTextByViewIds(root: AccessibilityNodeInfo?, ids: List<String>): String {
        for (id in ids) {
            val node = findByViewId(root, id) ?: continue
            val text = nodeText(node)
            if (text.isNotBlank()) return text
        }
        return ""
    }

    fun clickMatchingButton(root: AccessibilityNodeInfo?, labels: Collection<String>): Boolean {
        if (root == null) return false
        val wanted = labels.map { it.lowercase() }.toSet()
        return clickWalk(root, wanted)
    }

    fun nodeText(node: AccessibilityNodeInfo): String {
        val text = node.text?.toString().orEmpty()
        val desc = node.contentDescription?.toString().orEmpty()
        return listOf(text, desc).filter { it.isNotBlank() }.joinToString(" ")
    }

    private fun walk(node: AccessibilityNodeInfo, parts: MutableList<String>, limit: Int) {
        if (parts.size >= limit) return
        val text = nodeText(node)
        if (text.isNotBlank()) parts.add(text)
        for (i in 0 until node.childCount) {
            val child = node.getChild(i) ?: continue
            walk(child, parts, limit)
        }
    }

    private fun clickWalk(node: AccessibilityNodeInfo, labels: Set<String>): Boolean {
        val text = nodeText(node).lowercase()
        if (node.isClickable && labels.any { text == it || text.contains(it) }) {
            if (node.performAction(AccessibilityNodeInfo.ACTION_CLICK)) return true
        }
        for (i in 0 until node.childCount) {
            val child = node.getChild(i) ?: continue
            if (clickWalk(child, labels)) return true
        }
        return false
    }
}
