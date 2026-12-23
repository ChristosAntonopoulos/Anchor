using MongoDB.Bson.Serialization.Attributes;

namespace POS.Core.Entities.PhoneLock;

[BsonIgnoreExtraElements]
public class BannedInstallSettings
{
    [BsonElement("enabled")]
    public bool Enabled { get; set; } = true;

    [BsonElement("autoRemove")]
    public bool AutoRemove { get; set; } = true;

    [BsonElement("packages")]
    public List<BannedInstallPackage> Packages { get; set; } = DeviceGuardDefaults.DefaultBannedPackages();
}

[BsonIgnoreExtraElements]
public class BannedInstallPackage
{
    [BsonElement("packageName")]
    public string PackageName { get; set; } = string.Empty;

    [BsonElement("label")]
    public string Label { get; set; } = string.Empty;

    [BsonElement("aliases")]
    public List<string> Aliases { get; set; } = new();

    [BsonElement("playSearchTerms")]
    public List<string> PlaySearchTerms { get; set; } = new();

    [BsonElement("enabled")]
    public bool Enabled { get; set; } = true;

    [BsonElement("builtin")]
    public bool Builtin { get; set; }
}

[BsonIgnoreExtraElements]
public class AdultBlockSettings
{
    [BsonElement("enabled")]
    public bool Enabled { get; set; } = true;

    [BsonElement("domains")]
    public List<string> Domains { get; set; } = DeviceGuardDefaults.DefaultAdultDomains();

    [BsonElement("keywords")]
    public List<string> Keywords { get; set; } = DeviceGuardDefaults.DefaultAdultKeywords();

    [BsonElement("browserPackages")]
    public List<string> BrowserPackages { get; set; } = DeviceGuardDefaults.DefaultBrowserPackages();
}

[BsonIgnoreExtraElements]
public class PrivateDnsSettings
{
    [BsonElement("enabled")]
    public bool Enabled { get; set; } = true;

    /// <summary>DoT hostname. Default CleanBrowsing family filter; API-swappable to NextDNS / Control D.</summary>
    [BsonElement("hostname")]
    public string Hostname { get; set; } = DeviceGuardDefaults.DefaultPrivateDnsHostname;

    /// <summary>cleanbrowsing | nextdns | controld | custom</summary>
    [BsonElement("provider")]
    public string Provider { get; set; } = "cleanbrowsing";
}

[BsonIgnoreExtraElements]
public class OverrideExitSettings
{
    [BsonElement("enabled")]
    public bool Enabled { get; set; } = true;

    [BsonElement("chordHoldMs")]
    public int ChordHoldMs { get; set; } = 5000;

    [BsonElement("hiddenHoldMs")]
    public int HiddenHoldMs { get; set; } = 10000;

    [BsonElement("countdownSeconds")]
    public int CountdownSeconds { get; set; } = 60;

    [BsonElement("pausePhrase")]
    public string PausePhrase { get; set; } = DeviceGuardDefaults.DefaultPausePhrase;

    [BsonElement("releasePhrase")]
    public string ReleasePhrase { get; set; } = DeviceGuardDefaults.DefaultReleasePhrase;

    [BsonElement("tempPauseMinutes")]
    public int TempPauseMinutes { get; set; } = 15;

    [BsonElement("maxPausesPerDay")]
    public int MaxPausesPerDay { get; set; } = 1;

    [BsonElement("permanentCoolingHours")]
    public int PermanentCoolingHours { get; set; } = 24;
}

[BsonIgnoreExtraElements]
public class ProblematicAppsSettings
{
    [BsonElement("enabled")]
    public bool Enabled { get; set; } = true;

    [BsonElement("packages")]
    public List<ProblematicAppPackage> Packages { get; set; } = DeviceGuardDefaults.DefaultProblematicApps();
}

[BsonIgnoreExtraElements]
public class ProblematicAppPackage
{
    [BsonElement("packageName")]
    public string PackageName { get; set; } = string.Empty;

    [BsonElement("label")]
    public string Label { get; set; } = string.Empty;

    [BsonElement("aliases")]
    public List<string> Aliases { get; set; } = new();

    [BsonElement("enabled")]
    public bool Enabled { get; set; } = true;

    [BsonElement("builtin")]
    public bool Builtin { get; set; }
}

public static class DeviceGuardDefaults
{
    /// <summary>Verified Play package for Boo Dating (not enter.boo.dating).</summary>
    public const string BooPackage = "enterprises.dating.boo";

    public const string DefaultPrivateDnsHostname = "family-filter-dns.cleanbrowsing.org";
    public const string DefaultPausePhrase = "I need a 15 minute pause";
    public const string DefaultReleasePhrase = "I permanently release this phone lock";

    public static List<BannedInstallPackage> DefaultBannedPackages() => new()
    {
        new()
        {
            PackageName = BooPackage,
            Label = "Boo",
            Aliases = new() { "enter.boo.dating" },
            PlaySearchTerms = new() { "boo dating", "boo dating app", "enterprises.dating.boo" },
            Enabled = true,
            Builtin = true
        },
        new()
        {
            PackageName = "com.whatsapp",
            Label = "WhatsApp",
            Aliases = new(),
            PlaySearchTerms = new() { "whatsapp messenger", "com.whatsapp" },
            Enabled = true,
            Builtin = true
        },
        new()
        {
            PackageName = "com.whatsapp.w4b",
            Label = "WhatsApp Business",
            Aliases = new(),
            PlaySearchTerms = new() { "whatsapp business", "com.whatsapp.w4b" },
            Enabled = true,
            Builtin = true
        }
    };

    public static List<string> DefaultBrowserPackages() => new()
    {
        "com.android.chrome",
        "com.chrome.beta",
        "com.chrome.dev",
        "com.chrome.canary",
        "com.google.android.apps.chrome"
    };

    public const string InstagramPackage = "com.instagram.android";

    public static List<ProblematicAppPackage> DefaultProblematicApps() => new()
    {
        new()
        {
            PackageName = "com.android.chrome",
            Label = "Chrome",
            Aliases = new() { "com.chrome.beta", "com.chrome.dev", "com.chrome.canary", "com.google.android.apps.chrome" },
            Enabled = true,
            Builtin = true
        },
        new()
        {
            PackageName = InstagramPackage,
            Label = "Instagram",
            Aliases = new(),
            Enabled = true,
            Builtin = true
        }
    };

    public static List<string> DefaultAdultKeywords() => new()
    {
        "porn", "porno", "pornography", "xxx", "xxxx", "nsfw", "hentai", "rule34",
        "onlyfans", "fansly", "chaturbate", "livejasmin", "stripchat", "bongacams",
        "xvideos", "xnxx", "xhamster", "pornhub", "redtube", "youporn", "spankbang",
        "nhentai", "hanime", "motherless", "eporner", "hqporner", "tnaflix",
        "adult video", "adult videos", "sex video", "sex videos", "nude cam",
        "live sex", "free porn", "watch porn", "porn hub"
    };

    public static List<string> DefaultAdultDomains() => new()
    {
        "pornhub.com", "pornhub.org", "pornhub.net", "pornhubpremium.com",
        "xvideos.com", "xvideos2.com", "xvideos.es", "xvideos.red",
        "xnxx.com", "xnxx.tv", "xnxx.es", "xnxx-cdn.com",
        "xhamster.com", "xhamster.desi", "xhamster2.com", "xhday.com",
        "redtube.com", "redtube.net", "youporn.com", "youporngay.com",
        "spankbang.com", "spankbang.party", "txxx.com", "hclips.com",
        "tnaflix.com", "empflix.com", "eporner.com", "hqporner.com",
        "porntrex.com", "porn.com", "pornoxo.com", "pornone.com",
        "youjizz.com", "tube8.com", "xtube.com", "sunporno.com",
        "beeg.com", "txxx.tube", "sxyprn.com", "yourporn.sexy",
        "motherless.com", "heavy-r.com", "efukt.com", "theync.com",
        "onlyfans.com", "fansly.com", "manyvids.com", "chaturbate.com",
        "stripchat.com", "livejasmin.com", "bongacams.com", "cam4.com",
        "myfreecams.com", "camsoda.com", "streamate.com", "flirt4free.com",
        "adultfriendfinder.com", "ashleymadison.com",
        "nhentai.net", "nhentai.com", "e-hentai.org", "exhentai.org",
        "hanime.tv", "hentaihaven.xxx", "rule34.xxx", "rule34.paheal.net",
        "gelbooru.com", "danbooru.donmai.us", "sankakucomplex.com",
        "javhd.com", "javmost.com", "missav.com", "avgle.com", "jable.tv",
        "thisvid.com", "xvideos-cdn.com", "pornhub.org",
        "sex.com", "literotica.com", "imagefap.com", "nudevista.com",
        "ixxx.com", "alohatube.com", "drtuber.com", "slutload.com",
        "ashemaletube.com", "boyfriendtv.com", "gaymaletube.com",
        "fapello.com", "coomer.su", "kemono.su", "thothub.to",
        "brazzers.com", "realitykings.com", "bangbros.com", "naughtyamerica.com",
        "digitalplayground.com", "mofos.com", "twistys.com",
        "playboy.com", "penthouse.com", "xvideos.blog",
        "xhamsterlive.com", "stripchat.dev", "chaturbate.global",
        "omegle.com", "chatroulette.com", "bazoocam.org",
        "4tube.com", "fux.com", "pornhd.com", "porn300.com",
        "fuq.com", "gotporn.com", "pornmd.com", "anyporn.com",
        "xxxbunker.com", "pornktube.com", "upornia.com", "vjav.com",
        "netfapx.com", "ok.xxx", "abxxx.com", "hdzog.com",
        "tubegalore.com", "porndig.com", "theyarehuge.com",
        "perfectgirls.net", "sexvid.xxx", "4kporn.xxx",
        "xmoviesforyou.com", "sxyprn.net", "noodlemagazine.com",
        "whores.com", "daftsex.com", "tnaflix.net",
        "xnxx-video.com", "pornktube.tv", "hqcollect.com"
    };
}
