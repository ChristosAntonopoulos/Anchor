package com.pos.mobile.launcher

import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class LauncherPrefsTest {
    @Test
    fun startPageDefaultsToHomeConstant() {
        assertEquals("home", LauncherPrefs.PAGE_HOME)
        assertEquals("developer", LauncherPrefs.PAGE_DEVELOPER)
    }
}

class LauncherLayoutStoreTest {
    @Test
    fun defaultHomeHasNextTodayAndOkx() {
        val layout = LauncherLayoutStore.defaultLayout()
        assertEquals(
            listOf(WidgetRegistry.NEXT_ACTION, WidgetRegistry.TODAY, WidgetRegistry.OKX_ACCOUNT),
            layout.homeWidgets().map { it.typeId },
        )
        assertEquals(
            listOf(WidgetRegistry.PIPELINE, WidgetRegistry.CLUSTER),
            layout.developerWidgets().map { it.typeId },
        )
    }

    @Test
    fun migratesTradingBotAndServerToLiveDeveloperCards() {
        val raw = """
            {"schema":1,"widgets":[
              {"instanceId":"home-next","typeId":"next_action","placement":"HOME","order":0},
              {"instanceId":"home-today","typeId":"today_glance","placement":"HOME","order":1},
              {"instanceId":"dev-server","typeId":"server","placement":"DEVELOPER","order":0},
              {"instanceId":"dev-bot","typeId":"trading_bot","placement":"DEVELOPER","order":1}
            ],"favorites":[],"sawFavoritesPrompt":false}
        """.trimIndent()
        val layout = LauncherLayoutStore.parse(raw)
        assertEquals(LauncherLayoutStore.SCHEMA, layout.schema)
        assertEquals(
            listOf(WidgetRegistry.NEXT_ACTION, WidgetRegistry.TODAY, WidgetRegistry.OKX_ACCOUNT),
            layout.homeWidgets().map { it.typeId },
        )
        assertEquals(
            listOf(WidgetRegistry.PIPELINE, WidgetRegistry.CLUSTER),
            layout.developerWidgets().map { it.typeId },
        )
    }

    @Test
    fun migratesOkxFromDeveloperToHome() {
        val raw = """
            {"schema":4,"widgets":[
              {"instanceId":"home-next","typeId":"next_action","placement":"HOME","order":0},
              {"instanceId":"home-today","typeId":"today_glance","placement":"HOME","order":1},
              {"instanceId":"dev-pipeline","typeId":"pipeline","placement":"DEVELOPER","order":0},
              {"instanceId":"dev-cluster","typeId":"cluster","placement":"DEVELOPER","order":1},
              {"instanceId":"dev-okx","typeId":"okx_account","placement":"DEVELOPER","order":2,"settings":{"accountUrl":"http://example/okx"}}
            ],"favorites":[],"sawFavoritesPrompt":false}
        """.trimIndent()
        val layout = LauncherLayoutStore.parse(raw)
        assertEquals(LauncherLayoutStore.SCHEMA, layout.schema)
        assertEquals(
            listOf(WidgetRegistry.NEXT_ACTION, WidgetRegistry.TODAY, WidgetRegistry.OKX_ACCOUNT),
            layout.homeWidgets().map { it.typeId },
        )
        assertEquals("dev-okx", layout.homeWidgets().single { it.typeId == WidgetRegistry.OKX_ACCOUNT }.instanceId)
        assertEquals(
            "http://example/okx",
            layout.homeWidgets().single { it.typeId == WidgetRegistry.OKX_ACCOUNT }.settings.optString("accountUrl"),
        )
        assertEquals(
            listOf(WidgetRegistry.PIPELINE, WidgetRegistry.CLUSTER),
            layout.developerWidgets().map { it.typeId },
        )
    }

    @Test
    fun unknownSchemaFallsBackToDefault() {
        val layout = LauncherLayoutStore.parse("""{"schema":99,"widgets":[]}""")
        assertEquals(LauncherLayoutStore.SCHEMA, layout.schema)
        assertEquals(3, layout.homeWidgets().size)
    }

    @Test
    fun roundTripKeepsFavoritesAndCapsHome() {
        val raw = """
            {"schema":1,"sawFavoritesPrompt":true,"favorites":[{"packageName":"com.openai.chatgpt","className":"Main","userSerial":0,"label":"ChatGPT"}],"widgets":[
              {"instanceId":"a","typeId":"next_action","placement":"HOME","order":0},
              {"instanceId":"b","typeId":"today_glance","placement":"HOME","order":1},
              {"instanceId":"c","typeId":"okx_account","placement":"HOME","order":2},
              {"instanceId":"extra","typeId":"next_action","placement":"HOME","order":3},
              {"instanceId":"d","typeId":"server","placement":"DEVELOPER","order":0}
            ]}
        """.trimIndent()
        val layout = LauncherLayoutStore.parse(raw)
        assertEquals(3, layout.homeWidgets().size)
        assertEquals("a", layout.homeWidgets()[0].instanceId)
        assertEquals("ChatGPT", layout.favorites.single().label)
        assertTrue(layout.sawFavoritesPrompt)
        val again = LauncherLayoutStore.parse(layout.toJson().toString())
        assertEquals(layout.homeWidgets().map { it.instanceId }, again.homeWidgets().map { it.instanceId })
    }

    @Test
    fun skipsBlankTypeIds() {
        val layout = LauncherLayoutStore.parse(
            """{"schema":1,"widgets":[{"instanceId":"x","typeId":"","placement":"HOME","order":0},{"instanceId":"y","typeId":"today_glance","placement":"HOME","order":1}]}""",
        )
        assertEquals(
            listOf(WidgetRegistry.NEXT_ACTION, WidgetRegistry.TODAY, WidgetRegistry.OKX_ACCOUNT),
            layout.homeWidgets().map { it.typeId },
        )
    }
}

class InstalledAppsSearchTest {
    @Test
    fun prefixRanksAheadOfContains() {
        assertEquals(0, InstalledApps.matchRank("ChatGPT", "com.openai.chatgpt", "cha"))
        assertEquals(1, InstalledApps.matchRank("Voice Chat", "com.example.voice", "cha"))
        assertEquals(2, InstalledApps.matchRank("Notes", "com.openai.chatgpt.notes", "chatgpt"))
        assertEquals(null, InstalledApps.matchRank("Maps", "com.google.android.apps.maps", "wallet"))
    }

    @Test
    fun blankQueryMatchesEverything() {
        assertEquals(0, InstalledApps.matchRank("Wallet", "com.google.android.apps.walletnfcrel", "  "))
    }

    @Test
    fun cursorAndSpotifyMatchByName() {
        assertEquals(0, InstalledApps.matchRank("Cursor", "com.anysphere.cursor", "cur"))
        assertEquals(0, InstalledApps.matchRank("Spotify", "com.spotify.music", "spo"))
    }
}

class DockAppsTest {
    @Test
    fun dockHasPhoneWalletGrokCursorAndSpotify() {
        assertEquals("Phone", InstalledApps.PHONE_APP.label)
        assertEquals("Wallet", InstalledApps.WALLET_APP.label)
        assertEquals("Grok", InstalledApps.GROK_APP.label)
        assertEquals("Cursor", InstalledApps.CURSOR_APP.label)
        assertEquals("Spotify", InstalledApps.SPOTIFY_APP.label)
        assertEquals("ai.x.grok", InstalledApps.GROK)
        assertTrue(InstalledApps.GROK_APP.packages.contains("ai.x.grok"))
        assertTrue(InstalledApps.GROK_APP.names.contains("Grok Bot"))
        assertTrue(InstalledApps.PHONE_APP.packages.contains("com.google.android.dialer"))
        assertTrue(InstalledApps.PHONE_APP.packages.contains("com.android.dialer"))
        assertTrue(InstalledApps.CURSOR_APP.packages.contains("com.anysphere.cursor"))
        assertTrue(InstalledApps.SPOTIFY_APP.packages.contains("com.spotify.music"))
        assertEquals(DockMark.PHONE, InstalledApps.PHONE_APP.mark)
        assertEquals(DockMark.WALLET, InstalledApps.WALLET_APP.mark)
        assertEquals(DockMark.GROK, InstalledApps.GROK_APP.mark)
        assertEquals(DockMark.CURSOR, InstalledApps.CURSOR_APP.mark)
        assertEquals(DockMark.SPOTIFY, InstalledApps.SPOTIFY_APP.mark)
    }
}

class RecentAppsTest {
    @Test
    fun mergeKeepsNewestAndDropsOlderDuplicates() {
        val first = RecentEntry("com.instagram.android", "Main", "Instagram", 10)
        val later = RecentEntry("com.instagram.android", "Main", "Instagram", 40)
        val other = RecentEntry("com.spotify.music", "Main", "Spotify", 30)
        val ranked = RecentApps.merge(listOf(first, other), listOf(later))
        assertEquals(listOf("Instagram", "Spotify"), ranked.map { it.label })
        assertEquals(40L, ranked.first().atMs)
    }

    @Test
    fun parseRoundTripSkipsBlankPackages() {
        val parsed = RecentApps.parse("""[{"packageName":"com.openai.chatgpt","className":"Main","label":"ChatGPT","atMs":9},{"packageName":"","label":"Nope"}]""")
        assertEquals(listOf("ChatGPT"), parsed.map { it.label })
    }
}

class WidgetRegistryTest {
    @Test
    fun homePickerIncludesOkx() {
        assertEquals(
            listOf("Next Action", "Today", "OKX"),
            WidgetRegistry.picker(WidgetPlacement.HOME).map { it.title },
        )
        assertEquals(
            listOf("Pipeline", "Cluster", "Server"),
            WidgetRegistry.picker(WidgetPlacement.DEVELOPER).map { it.title },
        )
    }
}

class OkxAccountFormatTest {
    @Test
    fun formatsBalanceAndDayPnl() {
        assertEquals("$224.01", OkxStatusProvider.formatMoney(224.01354727906252, "USD"))
        assertEquals(
            "+$9.45 (+4.22%)",
            OkxStatusProvider.formatDayPnl(9.4485833456287935, 0.042178624732272643, "USD"),
        )
        assertEquals(
            "-$1.25 (-1.50%)",
            OkxStatusProvider.formatDayPnl(-1.25, -0.015, "USD"),
        )
    }

    @Test
    fun formatsUpdatedInAthens() {
        // 2026-11-28T22:11:40Z → 00:11 Europe/Athens (UTC+2 / EET)
        val ms = 1795903900654L
        assertEquals("updated 00:11", OkxStatusProvider.formatUpdatedAthens(ms))
    }

    @Test
    fun parsesAccountPayload() {
        val json = org.json.JSONObject(
            """
            {
              "balance": 224.01354727906252,
              "currency": "USD",
              "openTrades": 4,
              "dayPnl": 9.4485833456287935,
              "dayPnlPct": 0.042178624732272643,
              "updatedAt": "2026-11-28T22:11:40.6541283Z"
            }
            """.trimIndent(),
        )
        val snap = OkxAccountSnapshot.fromJson(json)
        assertEquals(4, snap.openTrades)
        assertEquals("USD", snap.currency)
        assertTrue(snap.balance > 224.0)
        assertTrue(snap.updatedAtMs != null)
    }

    @Test
    fun defaultAccountUrlIsConfigurableDataDefault() {
        assertEquals(
            "http://185.193.66.50:30091/api/okx/account",
            com.pos.mobile.OkxAccountClient.DEFAULT_ACCOUNT_URL,
        )
    }
}

class PipelineStatusLabelTest {
    @Test
    fun mapsKnownStatuses() {
        assertEquals("Succeeded", PipelineStatusProvider.statusLabel("succeeded"))
        assertEquals("Running", PipelineStatusProvider.statusLabel("running"))
        assertEquals("Failed", PipelineStatusProvider.statusLabel("failed"))
    }

    @Test
    fun defaultPipelinesUrlIsCaptainBotOrgBuilds() {
        assertEquals(
            "https://dev.azure.com/CaptainBot/_build",
            PipelineStatusProvider.DEFAULT_PIPELINES_URL,
        )
    }

    @Test
    fun mapsMultipleActiveRuns() {
        val json = org.json.JSONObject(
            """
            {
              "available":true,
              "status":"running",
              "name":"Anchor",
              "title":"Running · Anchor",
              "subtitle":"main · 12:00",
              "webUrl":"https://dev.azure.com/CaptainBot/Anchor/_build/results?buildId=1",
              "active":[
                {"status":"running","name":"Anchor","title":"Running · Anchor","subtitle":"main","webUrl":"https://dev.azure.com/CaptainBot/Anchor/_build/results?buildId=1"},
                {"status":"queued","name":"BotSystem","title":"Queued · BotSystem","subtitle":"master","webUrl":"https://dev.azure.com/CaptainBot/BotSystem/_build/results?buildId=2"}
              ]
            }
            """.trimIndent(),
        )
        val content = PipelineStatusProvider.fromApiJson(json)
        assertEquals(2, content.active.size)
        assertEquals("1 running · 1 queued", content.headline)
        assertEquals(null, content.webUrl)
        assertEquals("Anchor", content.active[0].name)
        assertEquals("BotSystem", content.active[1].name)
    }
}

class K8sWidgetParseTest {
    @Test
    fun parsesWidgetPayload() {
        val json = org.json.JSONObject(
            """
            {
              "status":"attention",
              "headline":"1 app needs attention",
              "generatedAt":"2026-11-13T16:00:00.000Z",
              "partial":false,
              "notes":[],
              "cluster":{"status":"healthy","nodesReady":3,"nodesTotal":3},
              "counts":{"appsHealthy":4,"appsDegraded":1,"appsOffline":0,"appsStarting":0,"podsRunning":12,"podsWithProblems":1,"deploymentsReady":5,"deploymentsTotal":6},
              "apps":[{"name":"pos-api","namespace":"pos","appKey":"pos-api","status":"Healthy","ready":"1/1","panelPath":"/apps/pos-api"}],
              "highlights":[{"severity":"warning","kind":"pod","name":"botsystem-api","namespace":"botsystem","status":"CrashLoop","detail":"Restarting","logsPath":"/api/pods/x/logs","panelPath":"/pods/x"}]
            }
            """.trimIndent(),
        )
        val snap = K8sWidgetSnapshot.fromJson(json)
        assertEquals("attention", snap.status)
        assertEquals(3, snap.nodesReady)
        assertEquals(4, snap.healthyCount())
        assertEquals(1, snap.problemsCount())
        assertEquals("pos-api", snap.apps.single().name)
        assertEquals("/api/pods/x/logs", snap.highlights.single().logsPath)
        assertTrue(snap.countsLine().contains("Nodes 3/3"))
        assertEquals("Attention", K8sStatusProvider.statusLabel("attention"))
        assertEquals("Critical", K8sStatusProvider.statusLabel("critical"))
    }

    @Test
    fun notDeployedPlaceholder() {
        val snap = K8sWidgetSnapshot.notDeployed()
        assertTrue(snap.notDeployed)
        assertEquals("unknown", snap.status)
    }

    @Test
    fun mapsAppsAndOverviewFallback() {
        val apps = org.json.JSONObject(
            """
            {
              "lastUpdated":"2026-11-13T17:00:00.0000000Z",
              "summary":{"total":3,"healthy":1,"degraded":0,"offline":2,"starting":0,"unknown":0},
              "apps":[
                {"appKey":"ok","displayName":"Ok App","namespace":"ok","userStatus":"Healthy","isSystem":false,"readyPods":1,"totalPods":1,"primaryUrl":null,"statusReason":""},
                {"appKey":"agrotrack","displayName":"Agrotrack","namespace":"agrotrack-backend","userStatus":"Offline","isSystem":false,"readyPods":0,"totalPods":1,"primaryUrl":null,"statusReason":"CrashLoopBackOff: restarting"},
                {"appKey":"worker","displayName":"Worker","namespace":"botsystem","userStatus":"Offline","isSystem":false,"readyPods":0,"totalPods":0,"primaryUrl":null,"statusReason":"Component worker is not fully ready."}
              ]
            }
            """.trimIndent(),
        )
        val overview = org.json.JSONObject(
            """
            {
              "healthStatus":"Warning",
              "totalNodes":1,
              "readyNodes":0,
              "runningPods":10,
              "failedPods":0,
              "pendingPods":0,
              "nodeStatusBreakdown":{"True":1},
              "lastUpdated":"2026-11-13T17:00:00.0000000Z"
            }
            """.trimIndent(),
        )
        val snap = K8sWidgetSnapshot.fromAppsAndOverview(apps, overview, includeSystem = false)
        assertEquals("critical", snap.status)
        assertEquals("2 apps offline", snap.headline)
        assertEquals(1, snap.nodesReady)
        assertEquals(1, snap.nodesTotal)
        assertEquals(1, snap.appsHealthy)
        assertEquals(2, snap.appsOffline)
        assertEquals(2, snap.problemsCount())
        assertTrue(snap.countsLine().contains("Nodes 1/1"))
        assertEquals("Agrotrack", snap.highlights.first().name)
        assertEquals("CrashLoopBackOff", snap.highlights.first().detail)
        assertEquals("/apps/agrotrack", snap.highlights.first().panelPath)
        assertTrue(!snap.notDeployed)
    }
}

