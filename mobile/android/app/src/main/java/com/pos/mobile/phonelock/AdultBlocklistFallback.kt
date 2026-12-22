package com.pos.mobile.phonelock

object AdultBlocklistFallback {
    val BROWSER_PACKAGES = setOf(
        "com.android.chrome",
        "com.chrome.beta",
        "com.chrome.dev",
        "com.chrome.canary",
        "com.google.android.apps.chrome",
    )

    val KEYWORDS = listOf(
        "porn", "porno", "pornography", "xxx", "xxxx", "nsfw", "hentai", "rule34",
        "onlyfans", "fansly", "chaturbate", "livejasmin", "stripchat", "bongacams",
        "xvideos", "xnxx", "xhamster", "pornhub", "redtube", "youporn", "spankbang",
        "nhentai", "hanime", "motherless", "eporner", "hqporner", "tnaflix",
        "adult video", "adult videos", "sex video", "sex videos", "nude cam",
        "live sex", "free porn", "watch porn", "porn hub",
    )

    val DOMAINS = listOf(
        "pornhub.com", "pornhub.org", "pornhub.net", "pornhubpremium.com",
        "xvideos.com", "xvideos2.com", "xvideos.es", "xvideos.red",
        "xnxx.com", "xnxx.tv", "xnxx.es", "xhamster.com", "xhamster.desi",
        "xhamster2.com", "redtube.com", "youporn.com", "spankbang.com",
        "txxx.com", "hclips.com", "tnaflix.com", "eporner.com", "hqporner.com",
        "porntrex.com", "porn.com", "youjizz.com", "tube8.com", "beeg.com",
        "motherless.com", "onlyfans.com", "fansly.com", "manyvids.com",
        "chaturbate.com", "stripchat.com", "livejasmin.com", "bongacams.com",
        "cam4.com", "myfreecams.com", "camsoda.com", "nhentai.net",
        "e-hentai.org", "hanime.tv", "rule34.xxx", "javhd.com", "missav.com",
        "brazzers.com", "xhamsterlive.com", "4tube.com", "tnaflix.net",
        "sxyprn.com", "fapello.com", "noodlemagazine.com",
    )

    val ADULT_TLDS = listOf(".xxx", ".porn", ".adult", ".sex", ".sexy")
}
