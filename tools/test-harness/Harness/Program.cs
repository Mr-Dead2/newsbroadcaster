using HarnessRuntime;
using Newtonsoft.Json.Linq;

var mode = args.Length > 0 ? args[0] : "previews";
var outDir = args.Length > 1 ? args[1] : "out";

switch (mode)
{
    case "previews": Previews.Run(outDir); break;
    case "tests": Environment.ExitCode = Tests.Run(); break;
    case "animation": Animation.Run(outDir); break;
    case "bench": Bench.Run(); break;
    default: Console.WriteLine("modes: previews <dir> | tests | animation <timeline.json> | bench"); break;
}

static class Sample
{
    public const string WipeImg = "https://img.example/wipe-day.png";
    public const string PatchImg = "https://img.example/patch-notes.png";

    public static readonly (string title, string img, string body, string type, string date)[] Posts =
    {
        ("Welcome to Frontier Rust", "", "Welcome survivor! Please read the rules with /rules and join our Discord for support.\\n\\nGroup limit: 4  •  Wipe: every Thursday 19:00", "Info", "2026-10-01 12:00"),
        ("Discord Giveaway Winners", "", "Congrats to the 3 winners of last week's skin giveaway! Open a ticket on Discord to claim your prize.", "Info", "2026-10-28 17:10"),
        ("Cheater Ban Wave", "", "We banned 14 accounts for cheating this week. Report suspicious players with F7 - every report is reviewed by an admin.", "Alert", "2026-11-01 20:45"),
        ("Patch 2.4 - Balance Changes", PatchImg, "Patch 2.4 is live.\\n\\n• Furnace smelt speed x2\\n• Recycler time reduced to 5s\\n• Custom loot tables updated for military crates\\n\\nFull changelog on our Discord.", "Update", "2026-11-03 16:00"),
        ("Server Maintenance Tonight", "", "The server will restart at 23:00 for a hardware upgrade. Expected downtime is about 15 minutes. Your bases and items are safe.", "Warning", "2026-11-04 21:30"),
        ("Wipe Day - Fresh Map Is Live", WipeImg,
            "The map has been wiped and a brand-new 4250 procedural map is live!\\n\\nWhat's new this wipe:\\n• Blueprints have been wiped\\n• New custom monument next to the Launch Site\\n• Scrap from barrels increased (x2)\\n• Airdrop event every Saturday at 20:00\\n\\nReminder: the group limit is 4 players and alliances count towards the limit. Raiding offline bases is allowed after 18:00 on Friday.\\n\\nGood luck out there and see you on the beach!",
            "Event", "2026-11-05 19:00"),
    };
}

static class Previews
{
    public static void Run(string outDir)
    {
        Sim.ResetAll();
        H.Boot();
        // A server with ImageLibrary, as most have: pictures are stored once and sent by id (here the id is the link,
        // which is what the renderer looks its sample pictures up by).
        H.Set("ImageLibrary", new FakePlugin("ImageLibrary") { Handler = (hook, args) => hook == "HasImage" ? (object)true : hook == "GetImage" ? args[0] : null });
        var admin = H.MakePlayer(76561198000000001, "DEDA", admin: true);
        var player = H.MakePlayer(76561198000000002, "Survivor", admin: false);

        foreach (var post in Sample.Posts)
            H.Console(null, $"news.show \"{post.title}\" \"{(string.IsNullOrEmpty(post.img) ? "-" : post.img)}\" \"{post.body}\" {post.type}");

        // Realistic dates/timestamps (oldest first was inserted first => index 0 newest).
        var baseTicks = new DateTime(2026, 11, 5, 19, 0, 0, DateTimeKind.Utc).Ticks;
        foreach (var post in Sample.Posts)
        {
            var a = H.AnnByTitle(post.title);
            H.ASet(a, "Date", post.date);
            var dt = DateTime.ParseExact(post.date, "yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
            H.ASet(a, "Timestamp", dt.Ticks);
        }
        H.Console(null, "news.poll \"Next Wipe: Pick The Map Size\" \"Vote for the map size of the next wipe! The winning size is announced on Thursday.\" \"3500 - small and fast|4250 - the classic|4500 - big, more monuments|Custom map\" Event");
        var poll = H.AnnByTitle("Next Wipe: Pick The Map Size");
        H.ASet(poll, "Date", "2026-11-05 20:30");
        H.ASet(poll, "Timestamp", new DateTime(2026, 11, 5, 20, 30, 0).Ticks);
        H.KeepNewestFirst();
        var pollVotes = (Dictionary<ulong, int>)H.AGet(poll, "PollVotes");
        int[] dist = { 9, 21, 11, 3 };
        ulong voter = 76561198200000000;
        for (int o = 0; o < dist.Length; o++) for (int k = 0; k < dist[o]; k++) pollVotes[voter++] = o;
        var welcome = H.AnnByTitle("Welcome to Frontier Rust");
        var wipe = H.AnnByTitle("Wipe Day - Fresh Map Is Live");
        var maint = H.AnnByTitle("Server Maintenance Tonight");
        var patch = H.AnnByTitle("Patch 2.4 - Balance Changes");
        H.Console(admin, $"news.admin.togglepin {H.Id(welcome)} 0");

        // Likes from a few players
        var liked = (HashSet<ulong>)H.AGet(wipe, "LikedPlayers");
        for (ulong i = 0; i < 23; i++) liked.Add(76561198100000000 + i);
        var likedP = (HashSet<ulong>)H.AGet(patch, "LikedPlayers");
        for (ulong i = 0; i < 9; i++) likedP.Add(76561198100000000 + i);
        var readW = (HashSet<ulong>)H.AGet(wipe, "ReadByPlayers");
        for (ulong i = 0; i < 61; i++) readW.Add(76561198100000000 + i);

        // The player has read two older posts.
        foreach (var a in new[] { welcome, H.AnnByTitle("Discord Giveaway Winners") })
            ((HashSet<ulong>)H.AGet(a, "ReadByPlayers")).Add(player.userID);

        // Newer features: a VIP-only post, a live countdown, a timed poll, an auto-deleting post and a draft.
        if (H.HasConsole("news.filter"))
        {
            Sim.Permission.CreateGroup("vip", "VIP", 0);
            Sim.Permission.AddUserGroup(player.UserIDString, "vip");
            long now = DateTime.UtcNow.Ticks;
            H.Console(null, "news.show \"VIP Weekend Kit Drop\" \"-\" \"VIPs: your weekend kit is ready. Type /kit vip to claim it before Sunday night.\" Info");
            var vipPost = H.AnnByTitle("VIP Weekend Kit Drop");
            H.ASet(vipPost, "Group", "vip");
            H.ASet(vipPost, "Date", "2026-11-05 12:00");
            H.ASet(vipPost, "Timestamp", new DateTime(2026, 11, 5, 12, 0, 0).Ticks);
            H.Console(null, "news.show \"Raid Base Event This Saturday\" \"-\" \"Join the community raid event this Saturday at 20:00!\\n\\nTeams of up to 4. The first team to break into the event base wins 5000 scrap.\\n\\nThe event base spawns next to the Launch Site. Bring explosives and meds!\" Event");
            var raid = H.AnnByTitle("Raid Base Event This Saturday");
            H.ASet(raid, "Date", "2026-11-05 21:15");
            H.ASet(raid, "Timestamp", new DateTime(2026, 11, 5, 21, 15, 0).Ticks);
            H.KeepNewestFirst();
            H.ASet(raid, "CountdownLabel", "Event starts in");
            H.ASet(raid, "CountdownTo", now + 2 * TimeSpan.TicksPerDay + 4 * TimeSpan.TicksPerHour + 30 * TimeSpan.TicksPerMinute + 12 * TimeSpan.TicksPerSecond);
            H.ASet(poll, "PollHours", 72);
            H.ASet(poll, "PollEndsAt", now + 30 * TimeSpan.TicksPerHour + 5 * TimeSpan.TicksPerMinute);
            H.ASet(maint, "ExpireDays", 1);
            H.ASet(maint, "ExpiresAt", now + 20 * TimeSpan.TicksPerHour + 5 * TimeSpan.TicksPerMinute);
            ((HashSet<ulong>)H.AGet(raid, "ReadByPlayers")).Add(player.userID);
            ((HashSet<ulong>)H.AGet(vipPost, "ReadByPlayers")).Add(player.userID);

            H.Console(admin, "news.admin.create");
            H.Console(admin, "news.editor.input title Halloween Event Recap");
            H.Console(admin, "news.editor.input text Thanks to everyone who joined the Halloween event! Winners and screenshots coming soon.");
            H.Console(admin, "news.editor.settype event");
            if (H.HasConsole("news.remind"))
            {
                // Scheduled for later: News Management shows it with SCHEDULED and PUBLISHES IN.
                H.Console(admin, "news.editor.toggle schedule");
                H.Console(admin, "news.editor.input schedule 2h");
                H.Console(admin, "news.editor.save");
                var recap = H.AnnByTitle("Halloween Event Recap");
                H.ASet(recap, "PublishAt", DateTime.UtcNow.Ticks + 2 * TimeSpan.TicksPerHour + 30 * TimeSpan.TicksPerSecond);
                H.ASet(recap, "Date", "2026-11-05 23:10");
                H.ASet(recap, "Timestamp", new DateTime(2026, 11, 5, 23, 10, 0).Ticks);
                H.KeepNewestFirst();
            }
            else H.Console(admin, "news.editor.savedraft");
        }

        H.Console(player, "news.close");
        H.Console(admin, "news.close");
        Sim.Advance(30);

        // 1) Toast notification for a fresh broadcast
        H.Call("ShowNotification", player, wipe, null, null);
        H.Save(player, outDir, "01_notification");
        H.Console(player, "news.close.notif");

        // 2) Popup with image
        H.Console(player, $"news.view {H.Id(wipe)}");
        H.Save(player, outDir, "02_popup_image");

        // 3) Popup without image
        H.Console(player, $"news.view {H.Id(maint)}");
        H.Save(player, outDir, "03_popup_text");

        // 4) Archive
        H.Console(player, "news.close");
        H.Chat(player, "news");
        H.Save(player, outDir, "04_archive");
        H.Console(player, "news.close");

        // 5) News Management with two posts selected
        H.Console(admin, "news.admin");
        H.Console(admin, $"news.admin.toggleselect {H.Id(H.AnnByTitle("Raid Base Event This Saturday"))} 0");
        H.Console(admin, $"news.admin.toggleselect {H.Id(wipe)} 0");
        H.Save(admin, outDir, "05_admin");

        if (H.HasConsole("news.admin.filter"))
        {
            // 5b) An admin who lost the editor mid-post finds it waiting
            H.Console(admin, "news.admin.clearsel 0");
            H.Console(admin, "news.admin.create");
            H.Console(admin, "news.editor.input title Server Rules Update");
            H.Console(admin, "news.editor.input text We changed two rules this week. Please read them before the wipe.");
            H.Console(admin, "news.close");
            var autosaves = (System.Collections.IDictionary)H.AGet(H.Get("autosaveData"), "EditorAutosaves");
            H.ASet(autosaves[(ulong)admin.userID], "SavedAt", DateTime.UtcNow.Ticks - 12 * TimeSpan.TicksPerMinute - TimeSpan.TicksPerSecond);
            H.Console(admin, "news.admin");
            H.Save(admin, outDir, "05b_admin_unsaved");
            H.Console(admin, "news.admin.discard");

            // 5c) Tab, search and sort
            H.Console(admin, "news.admin.filter published");
            H.Console(admin, "news.admin.search wipe");
            H.Console(admin, "news.admin.sort");
            H.Console(admin, "news.admin.sort");
            H.Save(admin, outDir, "05c_admin_filtered");
            H.Console(admin, "news.admin.filter reset");
            H.Console(admin, "news.admin.sort");
            H.Console(admin, "news.admin.sort");

            H.Console(admin, "news.admin");
        }

        // 6) Delete confirmation
        H.Console(admin, $"news.admin.delconfirm {H.Id(maint)}");
        H.Save(admin, outDir, "06_delete_confirm");
        H.Console(admin, "news.confirm.close");
        H.Console(admin, "news.admin.clearsel 0");

        // 7) Editor (editing an existing post)
        H.Console(admin, $"news.admin.edit {H.Id(wipe)}");
        H.Save(admin, outDir, "07_editor");
        H.Console(admin, "news.editor.cancel");

        // 7b) Editor for a brand-new post (newer versions show option toggles incl. Discord)
        if (H.HasConsole("news.editor.settype"))
        {
            H.CfgSet("Discord.Enabled", true);
            H.CfgSet("Discord.WebhookUrl", "https://discord.com/api/webhooks/1/x");
            H.Console(admin, "news.admin.create");
            H.Console(admin, "news.editor.input title Raid Base Event This Saturday");
            H.Console(admin, "news.editor.input text Join the community raid event this Saturday at 20:00!\\n\\nTeams of up to 4. The first team to break into the event base wins 5000 scrap.");
            H.Console(admin, "news.editor.settype event");
            H.Console(admin, "news.editor.toggle pin");
            if (H.HasConsole("news.filter"))
            {
                H.Console(admin, "news.editor.input image https://i.imgur.com/raid-event.png");
                H.Console(admin, "news.editor.input cdlabel Event starts in");
                H.Console(admin, "news.editor.input cdtime 2d 4h");
                for (int k = 0; k < 3; k++) H.Console(admin, "news.editor.toggle expire");
            }
            H.Save(admin, outDir, "07b_editor_new");
            H.Console(admin, "news.editor.cancel");
            H.CfgSet("Discord.Enabled", false);
        }

        // 7c) Editor with a poll
        if (H.HasConsole("news.vote"))
        {
            H.Console(admin, "news.admin.create");
            H.Console(admin, "news.editor.input title Next Wipe: Pick The Map Size");
            H.Console(admin, "news.editor.input text Vote for the map size of the next wipe! The winning size is announced on Thursday.");
            H.Console(admin, "news.editor.settype event");
            H.Console(admin, "news.editor.toggle poll");
            H.Console(admin, "news.editor.input poll1 3500 - small and fast");
            H.Console(admin, "news.editor.input poll2 4250 - the classic");
            H.Console(admin, "news.editor.input poll3 4500 - big, more monuments");
            H.Console(admin, "news.editor.input poll4 Custom map");
            H.Console(admin, "news.editor.toggle notify");
            H.Console(admin, "news.editor.toggle notify");
            if (H.HasConsole("news.filter"))
                for (int k = 0; k < 4; k++) H.Console(admin, "news.editor.toggle polltimer");
            H.Save(admin, outDir, "07c_editor_poll");
            H.Console(admin, "news.editor.cancel");
        }

        // 8) Themes
        H.Console(admin, "news.admin.themes");
        H.Save(admin, outDir, "08_themes");

        // Extra screens that only exist in newer versions
        if (H.HasConsole("news.editor.preview"))
        {
            H.Console(admin, $"news.admin.edit {H.Id(wipe)}");
            H.Console(admin, "news.editor.preview");
            H.Save(admin, outDir, "09_editor_preview");
            H.Console(admin, "news.editor.cancel");
        }

        if (H.HasConsole("news.vote"))
        {
            H.Console(admin, "news.close");
            H.Console(player, $"news.view {H.Id(poll)}");
            H.Save(player, outDir, "10a_popup_poll_vote");
            H.Console(player, $"news.vote {H.Id(poll)} 1");
            H.Save(player, outDir, "10b_popup_poll_results");
        }

        if (H.HasConsole("news.filter"))
        {
            // 11) Archive filtered to events
            H.Console(player, "news.close");
            H.Chat(player, "news");
            H.Console(player, "news.filter event");
            H.Save(player, outDir, "11_archive_filtered");

            // 12) Player settings over the archive
            H.Console(player, "news.search.clear");
            H.Console(player, "news.settings");
            H.Console(player, "news.settings.toggle sound");
            H.Save(player, outDir, "12_settings");
            H.Console(player, "news.settings.toggle sound");
            H.Console(player, "news.confirm.close");

            // 13) Popup with a live countdown
            H.Console(player, $"news.view {H.Id(H.AnnByTitle("Raid Base Event This Saturday"))}");
            H.Save(player, outDir, "13_popup_countdown");
        }

        if (H.HasConsole("news.remind"))
        {
            var raid = H.AnnByTitle("Raid Base Event This Saturday");

            // 13b) REMIND ME pressed
            H.Console(player, $"news.remind {H.Id(raid)}");
            H.Save(player, outDir, "13b_popup_reminder_set");
            H.Console(player, "news.close");

            // 15) The reminder toast, five minutes before the event
            long countdownTo = (long)H.AGet(raid, "CountdownTo");
            H.ASet(raid, "CountdownTo", DateTime.UtcNow.Ticks + 5 * TimeSpan.TicksPerMinute + 20 * TimeSpan.TicksPerSecond);
            H.Call("ShowNotification", player, raid, null, null, true);
            H.Save(player, outDir, "15_notification_reminder");
            H.Console(player, "news.close.notif");
            H.ASet(raid, "CountdownTo", countdownTo);

            // 14) A must-read post: it opens on join and stays until the player confirms it
            H.Call("API_CreateNews", new Dictionary<string, object>
            {
                ["title"] = "Server Rules - Please Read",
                ["type"] = "Warning",
                ["mustRead"] = true,
                ["notify"] = false,
                ["discord"] = false,
                ["author"] = "DEDA",
                ["text"] = "Please read the rules before you play. Breaking them gets you banned.\n\n1. No cheating, scripting or exploiting.\n2. Group limit: 4 players, alliances count.\n3. No racism or harassment in chat.\n4. Offline raiding is allowed after 18:00 on Friday.\n5. Admins never ask for your password.\n\nQuestions? Open a ticket on our Discord."
            });
            var rules = H.AnnByTitle("Server Rules - Please Read");
            H.ASet(rules, "Date", "2026-11-05 22:00");
            H.ASet(rules, "Timestamp", new DateTime(2026, 11, 5, 22, 0, 0).Ticks);
            H.KeepNewestFirst();
            H.Console(player, $"news.view {H.Id(rules)}");
            H.Save(player, outDir, "14_popup_mustread");
            H.Console(player, "news.close");

            // 7d) Scheduling a post for a set time
            H.Console(admin, "news.close");
            H.Console(admin, "news.admin.create");
            H.Console(admin, "news.editor.input title Airdrop Event Tonight");
            H.Console(admin, "news.editor.input text Three airdrops land at Launch Site, Airfield and Dome tonight. The first team to loot all three wins 2000 scrap!");
            H.Console(admin, "news.editor.toggle schedule");
            H.Console(admin, "news.editor.input schedule 2h");
            H.Console(admin, "news.editor.settype event");
            H.Save(admin, outDir, "07d_editor_schedule");
            H.Console(admin, "news.editor.cancel");

            // 7e) A wipe post: a template whose copy publishes itself after every map wipe
            H.Console(admin, "news.admin.create");
            H.Console(admin, "news.editor.input title Fresh Wipe On {server}");
            H.Console(admin, $"news.editor.input image {Sample.WipeImg}");
            H.Console(admin, "news.editor.input text The map has been wiped! Seed {seed}, map size {size}, wiped on {date}.\n\nBlueprints are wiped too. Group limit: 4. Good luck out there!");
            H.Console(admin, "news.editor.settype event");
            H.Console(admin, "news.editor.toggle pin");
            for (int k = 0; k < 3; k++) H.Console(admin, "news.editor.toggle schedule");
            H.Save(admin, outDir, "07e_editor_wipe");
            H.Console(admin, "news.editor.cancel");
        }

        Console.WriteLine($"previews done. data writes={Sim.DataWrites} hooks={Sim.Hooks.Count} webreq={Sim.WebRequests.Count}");
        if (Sim.MissingLangKeys.Count > 0) Console.WriteLine("!! missing lang keys: " + string.Join(", ", Sim.MissingLangKeys));
    }
}

// Records one player's client UI at points in time (plus the button that was clicked) for render/anim.js.
static class Animation
{
    public static void Run(string outPath)
    {
        Sim.Quiet = true;
        Previews.Run(Path.Combine(Path.GetTempPath(), "nb-anim-previews"));
        var admin = BasePlayer.Find("DEDA");
        var player = BasePlayer.Find("Survivor");
        foreach (var p in new[] { admin, player }) { H.Console(p, "news.close"); H.Console(p, "news.close.notif"); }
        Sim.Advance(10);

        var wipe = H.AnnByTitle("Wipe Day - Fresh Map Is Live");
        var poll = H.AnnByTitle("Next Wipe: Pick The Map Size");
        ((Dictionary<ulong, int>)H.AGet(poll, "PollVotes")).Remove(player.userID);
        ((HashSet<ulong>)H.AGet(wipe, "LikedPlayers")).Remove(player.userID);

        var frames = new JArray();
        void Frame(double t, string click = null)
        {
            frames.Add(new JObject { ["t"] = t, ["click"] = click, ["elements"] = JArray.Parse(Sim.Snapshot(player)) });
        }
        void Click(double t, string command)
        {
            H.Console(player, command);
            Frame(t, command);
            Sim.Advance(1.5);
        }

        Frame(0);
        H.Console(null, $"news.resend {H.Id(wipe)}");          // toast slides... fades in
        Frame(0.6);
        Click(2.8, $"news.view {H.Id(wipe)}");                 // open from the toast
        Click(5.6, $"news.like {H.Id(wipe)}");                 // like pops
        Click(7.2, $"news.view {H.Id(poll)} direct");          // previous post (the poll)
        Click(9.6, $"news.vote {H.Id(poll)} 1");               // vote: result bars fade in
        Click(12.2, "news.page 0");                            // archive: rows cascade, no blink
        Click(15.4, "news.close");
        H.CfgSet("Notification.Enabled", false);               // broadcast popup with live countdown
        H.Console(null, "news.show \"Server Restart In 10 Minutes\" \"-\" \"The server restarts at 23:00 for an update. Please get somewhere safe - your base and items are saved.\" Warning");
        Frame(16.2);

        File.WriteAllText(outPath, new JObject { ["duration"] = 21.0, ["frames"] = frames, ["files"] = H.StoredFilesJson() }.ToString(Newtonsoft.Json.Formatting.None));
        Console.WriteLine($"timeline: {frames.Count} frames -> {outPath}");
    }
}

// What the plugin itself costs on the server: time and memory to build and serialise one screen, and to
// handle one broadcast. The simulated client is switched off, so only plugin code is measured.
static class Bench
{
    const System.Reflection.BindingFlags All = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;

    static void Measure(string name, int runs, Action action)
    {
        // Warm up until the runtime has finished optimising the code, or the first screen looks slow.
        for (int round = 0; round < 3; round++)
        {
            for (int i = 0; i < Math.Max(60, runs / 4); i++) action();
            System.Threading.Thread.Sleep(150);
        }
        GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < runs; i++) action();
        watch.Stop();
        bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
        Console.WriteLine($"  {name,-46} {watch.Elapsed.TotalMilliseconds * 1000 / runs,8:0} us   {bytes / 1024.0 / runs,8:0.0} KB");
    }

    public static void Run()
    {
        Sim.ResetAll();
        Sim.Quiet = true;
        H.Boot();
        H.Set("ImageLibrary", new FakePlugin("ImageLibrary") { Handler = (hook, args) => hook == "HasImage" ? (object)true : hook == "GetImage" ? (object)"1234567890" : null });
        var admin = H.MakePlayer(76561198000000001, "DEDA", admin: true);
        var player = H.MakePlayer(76561198000000002, "Survivor");
        H.CfgSet("General.MaxStoredAnnouncements", 500);
        Sim.SkipClient = true;

        // 200 stored posts: every 4th with a picture, every 5th with a poll, a few pinned, read by 300 players.
        for (int i = 0; i < 200; i++)
        {
            var options = new Dictionary<string, object> { ["title"] = "Post number " + i, ["text"] = "Some text for post " + i + ". " + new string('x', 200), ["type"] = new[] { "Info", "Event", "Update", "Alert", "Warning" }[i % 5], ["notify"] = false };
            if (i % 4 == 0) options["imageUrl"] = "https://img.example/p" + i + ".png";
            if (i % 5 == 0) options["pollOptions"] = new[] { "Yes", "No", "Maybe" };
            if (i % 50 == 0) options["pinned"] = true;
            H.Call("API_CreateNews", options);
        }
        foreach (var ann in H.Announcements)
            for (ulong reader = 0; reader < 300; reader++) ((HashSet<ulong>)H.AGet(ann, "ReadByPlayers")).Add(76561198100000000 + reader);

        object newest = H.Ann(0);
        object direct = Enum.Parse(H.T.GetNestedType("PopupOrigin", All), "Direct");
        var showHistory = H.T.GetMethod("ShowHistory", All);
        var showPopup = H.T.GetMethod("ShowPopup", All);
        var showAdmin = H.T.GetMethod("ShowAdminList", All);
        var buildToast = H.T.GetMethod("BuildToast", All);
        var countUnread = H.T.GetMethod("CountUnread", All);
        var save = H.T.GetMethod("SaveAnnouncements", All);
        var saveData = H.T.GetMethod("SaveData", All);
        var parts = H.T.GetNestedType("DataParts", All);
        object activityPart = Enum.ToObject(parts, 4), playersPart = Enum.ToObject(parts, 2);
        var check = H.T.GetMethod("CheckScheduled", All);

        Console.WriteLine("200 stored posts, per call:");
        Measure("archive page (ShowHistory)", 2000, () => showHistory.Invoke(H.P, new object[] { player, 0 }));
        H.Console(player, "news.search number 1");
        Measure("archive page with a search", 2000, () => showHistory.Invoke(H.P, new object[] { player, 0 }));
        H.Console(player, "news.search.clear");
        Measure("popup (ShowPopup)", 2000, () => showPopup.Invoke(H.P, new object[] { player, newest, direct, false }));
        Measure("toast (BuildToast, once per language)", 2000, () => buildToast.Invoke(H.P, new object[] { player, newest, "Title", "NewsNotificationUI.1", false }));
        Measure("News Management (ShowAdminList)", 1000, () => showAdmin.Invoke(H.P, new object[] { admin, 0 }));
        H.Console(admin, "news.admin.create");
        var showEditor = H.T.GetMethod("ShowEditor", All);
        Measure("editor (ShowEditor)", 1000, () => showEditor.Invoke(H.P, new object[] { admin }));
        H.Console(admin, "news.editor.cancel");
        Measure("unread count (CountUnread)", 5000, () => countUnread.Invoke(H.P, new object[] { player }));
        Measure("schedule check, nothing due", 5000, () => check.Invoke(H.P, null));
        Measure("save News.json (admin action)", 50, () => save.Invoke(H.P, null));
        Measure("save Activity.json (300 readers a post)", 20, () => saveData.Invoke(H.P, new[] { activityPart }));

        // A big server late in a wipe: the newest 50 posts were each read by 3000 players and liked by 500.
        for (int n = 0; n < 50; n++)
        {
            var reads = (HashSet<ulong>)H.AGet(H.Ann(n), "ReadByPlayers");
            var likes = (HashSet<ulong>)H.AGet(H.Ann(n), "LikedPlayers");
            for (ulong reader = 0; reader < 3000; reader++) reads.Add(76561198200000000 + reader);
            for (ulong liker = 0; liker < 500; liker++) likes.Add(76561198200000000 + liker);
        }
        Measure("save Activity.json (3000 readers a post)", 10, () => saveData.Invoke(H.P, new[] { activityPart }));
        for (ulong p = 0; p < 3000; p++) ((Dictionary<ulong, long>)H.AGet(H.Get("playerData"), "LastSeenNews"))[76561198200000000 + p] = DateTime.UtcNow.Ticks;
        Measure("save Players.json (3000 players)", 20, () => saveData.Invoke(H.P, new[] { playersPart }));
        Console.WriteLine($"  file sizes: News {Sim.DataFiles["NewsBroadcaster/News"].Length / 1024} KB, Activity {Sim.DataFiles["NewsBroadcaster/Activity"].Length / 1024} KB, Players {Sim.DataFiles["NewsBroadcaster/Players"].Length / 1024} KB");
        Measure("archive page, 3000 readers a post", 2000, () => showHistory.Invoke(H.P, new object[] { player, 0 }));

        for (ulong i = 0; i < 98; i++) H.MakePlayer(76561198000001000 + i, "Player" + i);
        Console.WriteLine("100 players online:");
        Measure("broadcast one post (toast to everyone)", 50, () => H.Call("NotifyPlayers", newest));
    }
}
