package com.pos.mobile.launcher

import android.content.Context
import org.json.JSONArray
import org.json.JSONObject
import java.io.File
import java.util.UUID

object LauncherLayoutStore {
    const val SCHEMA = 5
    const val HOME_CAP = 3
    const val DEVELOPER_CAP = 6
    private const val FILE = "launcher_layout.json"

    fun load(context: Context): LauncherLayout {
        val file = File(context.filesDir, FILE)
        if (!file.exists()) return defaultLayout()
        return try {
            val raw = file.readText()
            val beforeSchema = try {
                org.json.JSONObject(raw).optInt("schema", 0)
            } catch (_: Exception) {
                0
            }
            val layout = parse(raw)
            if (beforeSchema != SCHEMA) {
                save(context, layout)
            }
            layout
        } catch (_: Exception) {
            defaultLayout()
        }
    }

    fun save(context: Context, layout: LauncherLayout) {
        val payload = layout.capped().toJson().toString()
        val file = File(context.filesDir, FILE)
        val tmp = File(context.filesDir, "$FILE.tmp")
        tmp.writeText(payload)
        if (!tmp.renameTo(file)) {
            file.writeText(payload)
            tmp.delete()
        }
    }

    fun defaultLayout(): LauncherLayout {
        return LauncherLayout(
            schema = SCHEMA,
            widgets = listOf(
                WidgetInstance("home-next", WidgetRegistry.NEXT_ACTION, WidgetPlacement.HOME, 0),
                WidgetInstance("home-today", WidgetRegistry.TODAY, WidgetPlacement.HOME, 1),
                WidgetInstance("home-okx", WidgetRegistry.OKX_ACCOUNT, WidgetPlacement.HOME, 2),
                WidgetInstance("dev-pipeline", WidgetRegistry.PIPELINE, WidgetPlacement.DEVELOPER, 0),
                WidgetInstance("dev-cluster", WidgetRegistry.CLUSTER, WidgetPlacement.DEVELOPER, 1),
            ),
            favorites = emptyList(),
            sawFavoritesPrompt = false,
        )
    }

    fun parse(raw: String): LauncherLayout {
        val json = JSONObject(raw)
        val schema = json.optInt("schema", 0)
        if (schema !in 1..SCHEMA) return defaultLayout()
        val widgets = json.optJSONArray("widgets") ?: JSONArray()
        val favorites = json.optJSONArray("favorites") ?: JSONArray()
        val mapped = (0 until widgets.length()).mapNotNull { index ->
            val item = widgets.optJSONObject(index) ?: return@mapNotNull null
            val rawTypeId = item.optString("typeId")
            if (rawTypeId.isBlank()) return@mapNotNull null
            // Legacy migrations: sample trading_bot → pipeline; sample server → cluster.
            val typeId = when (rawTypeId) {
                WidgetRegistry.TRADING_BOT -> WidgetRegistry.PIPELINE
                WidgetRegistry.SERVER -> WidgetRegistry.CLUSTER
                else -> rawTypeId
            }
            WidgetInstance(
                instanceId = item.optString("instanceId").ifBlank { UUID.randomUUID().toString() },
                typeId = typeId,
                placement = if (item.optString("placement") == WidgetPlacement.DEVELOPER.name) {
                    WidgetPlacement.DEVELOPER
                } else {
                    WidgetPlacement.HOME
                },
                order = item.optInt("order", index),
                settings = item.optJSONObject("settings") ?: JSONObject(),
            )
        }.sortedBy { it.order }
        val withDefaults = ensurePageDefaults(mapped)
        return LauncherLayout(
            schema = SCHEMA,
            widgets = withDefaults,
            favorites = (0 until favorites.length()).mapNotNull { index ->
                val item = favorites.optJSONObject(index) ?: return@mapNotNull null
                FavoriteApp(
                    packageName = item.optString("packageName"),
                    className = item.optString("className"),
                    userSerial = item.optLong("userSerial"),
                    label = item.optString("label"),
                ).takeIf { it.packageName.isNotBlank() && it.className.isNotBlank() }
            },
            sawFavoritesPrompt = json.optBoolean("sawFavoritesPrompt", false),
        ).capped()
    }

    /**
     * Home: Next, Today, then OKX (migrate OKX off Developer if needed).
     * Developer: Pipeline, then Cluster. Settings stay on the instance JSON.
     */
    private fun ensurePageDefaults(widgets: List<WidgetInstance>): List<WidgetInstance> {
        val home = widgets.filter { it.placement == WidgetPlacement.HOME }.toMutableList()
        val developer = widgets.filter { it.placement == WidgetPlacement.DEVELOPER }.toMutableList()

        // Move any Developer OKX onto Home, preserving instance id + settings.
        val orphanOkx = developer.filter { it.typeId == WidgetRegistry.OKX_ACCOUNT }
        developer.removeAll { it.typeId == WidgetRegistry.OKX_ACCOUNT }
        orphanOkx.forEach { okx ->
            if (home.none { it.typeId == WidgetRegistry.OKX_ACCOUNT }) {
                home.add(okx.copy(placement = WidgetPlacement.HOME, instanceId = okx.instanceId.ifBlank { "home-okx" }))
            }
        }

        fun takeOrCreate(
            pool: MutableList<WidgetInstance>,
            typeId: String,
            instanceId: String,
            placement: WidgetPlacement,
        ): WidgetInstance {
            val existing = pool.firstOrNull { it.typeId == typeId }
            pool.removeAll { it.typeId == typeId }
            return existing?.copy(placement = placement)
                ?: WidgetInstance(instanceId, typeId, placement, 0)
        }

        val next = takeOrCreate(home, WidgetRegistry.NEXT_ACTION, "home-next", WidgetPlacement.HOME)
        val today = takeOrCreate(home, WidgetRegistry.TODAY, "home-today", WidgetPlacement.HOME)
        val okx = takeOrCreate(home, WidgetRegistry.OKX_ACCOUNT, "home-okx", WidgetPlacement.HOME)
        val homeRest = home.filterNot {
            it.typeId == WidgetRegistry.NEXT_ACTION ||
                it.typeId == WidgetRegistry.TODAY ||
                it.typeId == WidgetRegistry.OKX_ACCOUNT
        }
        val orderedHome = listOf(next, today, okx) + homeRest

        val pipeline = takeOrCreate(developer, WidgetRegistry.PIPELINE, "dev-pipeline", WidgetPlacement.DEVELOPER)
        val cluster = takeOrCreate(developer, WidgetRegistry.CLUSTER, "dev-cluster", WidgetPlacement.DEVELOPER)
        val developerRest = developer.filterNot {
            it.typeId == WidgetRegistry.PIPELINE || it.typeId == WidgetRegistry.CLUSTER
        }
        val orderedDeveloper = listOf(pipeline, cluster) + developerRest

        return orderedHome.mapIndexed { index, widget -> widget.copy(order = index, placement = WidgetPlacement.HOME) } +
            orderedDeveloper.mapIndexed { index, widget -> widget.copy(order = index, placement = WidgetPlacement.DEVELOPER) }
    }
}

data class LauncherLayout(
    val schema: Int,
    val widgets: List<WidgetInstance>,
    val favorites: List<FavoriteApp>,
    val sawFavoritesPrompt: Boolean,
) {
    fun homeWidgets() = widgets.filter { it.placement == WidgetPlacement.HOME }.sortedBy { it.order }.take(LauncherLayoutStore.HOME_CAP)
    fun developerWidgets() = widgets.filter { it.placement == WidgetPlacement.DEVELOPER }.sortedBy { it.order }.take(LauncherLayoutStore.DEVELOPER_CAP)

    fun capped(): LauncherLayout {
        val home = homeWidgets().mapIndexed { index, widget -> widget.copy(order = index) }
        val developer = developerWidgets().mapIndexed { index, widget -> widget.copy(order = index) }
        return copy(widgets = home + developer, favorites = favorites.take(5))
    }

    fun toJson(): JSONObject {
        val list = JSONArray()
        widgets.forEach { widget ->
            list.put(
                JSONObject()
                    .put("instanceId", widget.instanceId)
                    .put("typeId", widget.typeId)
                    .put("placement", widget.placement.name)
                    .put("order", widget.order)
                    .put("settings", widget.settings),
            )
        }
        val favs = JSONArray()
        favorites.forEach { favorite ->
            favs.put(
                JSONObject()
                    .put("packageName", favorite.packageName)
                    .put("className", favorite.className)
                    .put("userSerial", favorite.userSerial)
                    .put("label", favorite.label),
            )
        }
        return JSONObject()
            .put("schema", schema)
            .put("widgets", list)
            .put("favorites", favs)
            .put("sawFavoritesPrompt", sawFavoritesPrompt)
    }
}
