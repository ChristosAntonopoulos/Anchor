package com.pos.mobile.launcher

import android.content.Context

object WidgetRegistry {
    const val NEXT_ACTION = "next_action"
    const val TODAY = "today_glance"
    const val PIPELINE = "pipeline"
    const val CLUSTER = "cluster"
    const val SERVER = "server"
    const val TRADING_BOT = "trading_bot"
    const val OKX_ACCOUNT = "okx_account"

    fun definitions(): List<WidgetDefinition> = listOf(
        WidgetDefinition(NEXT_ACTION, "Next Action", WidgetPlacement.HOME) { context, instance ->
            NextActionProvider(context, instance)
        },
        WidgetDefinition(TODAY, "Today", WidgetPlacement.HOME) { context, instance ->
            TodayGlanceProvider(context, instance)
        },
        WidgetDefinition(PIPELINE, "Pipeline", WidgetPlacement.DEVELOPER) { context, instance ->
            PipelineStatusProvider(context, instance)
        },
        WidgetDefinition(CLUSTER, "Cluster", WidgetPlacement.DEVELOPER) { context, instance ->
            K8sStatusProvider(context, instance)
        },
        WidgetDefinition(OKX_ACCOUNT, "OKX", WidgetPlacement.DEVELOPER) { context, instance ->
            OkxStatusProvider(context, instance)
        },
        // Legacy sample server slot — still available in Edit Home picker.
        WidgetDefinition(SERVER, "Server", WidgetPlacement.DEVELOPER) { _, instance ->
            SampleStatusProvider(instance, SampleCatalog.server(), "server")
        },
    )

    fun get(typeId: String): WidgetDefinition? = definitions().find { it.typeId == typeId }

    fun titleFor(typeId: String): String = get(typeId)?.title ?: typeId

    fun picker(placement: WidgetPlacement): List<WidgetDefinition> =
        definitions().filter { it.placement == placement }

    fun create(context: Context, instance: WidgetInstance): WidgetContentProvider? {
        val definition = get(instance.typeId) ?: return null
        return definition.factory(context.applicationContext, instance)
    }
}
