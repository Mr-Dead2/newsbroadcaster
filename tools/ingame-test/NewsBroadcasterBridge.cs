using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Oxide.Core;
using Oxide.Core.Plugins;
using UnityEngine;

namespace Oxide.Plugins
{
    // Remote console for a TEST SERVER, through one GitHub issue. Never install it on a live server and never ship it.
    //
    // It is for a test server you can't reach from your desk (a hosted server): you, or a Claude Code session
    // working on this repository, post console commands to a GitHub issue, and this plugin runs them and posts
    // the console output back to the same issue.
    //   1. Every few seconds it reads the new comments of the issue.
    //   2. A comment from an allowed GitHub user that contains a ```nbbridge code block has each line of the
    //      block run as a server console command, if "Allowed commands" in its config permits that line.
    //   3. Everything the server console printed meanwhile is posted back to the issue as one comment.
    // IP addresses are blanked out in what it posts, because the issue may be public.
    // Setup and the command format: tools/ingame-test/README.md, "Remote testing through GitHub".
    [Info("NewsBroadcasterBridge", "DEDA", "1.0.0")]
    [Description("Test servers only: runs allowed console commands posted to a GitHub issue and posts the console output back")]
    public class NewsBroadcasterBridge : RustPlugin
    {
        [PluginReference] private Plugin NewsBroadcaster, NewsBroadcasterTest, ImageLibrary;

        private const string DataFile = "NewsBroadcasterBridge";
        private const string Api = "https://api.github.com/repos/";
        private const string BlockStart = "```nbbridge";
        private const int MaxLines = 40;
        private const float MaxWaitSeconds = 120f;
        private const float SecondsAfterReload = 10f;
        private const int MaxOutputChars = 60000;
        private static readonly Regex ResultMarker = new Regex(@"nbbridge result for comment (\d+)", RegexOptions.Compiled);
        private static readonly Regex IpAddress = new Regex(@"\b\d{1,3}(?:\.\d{1,3}){3}(?::\d+)?\b", RegexOptions.Compiled);
        private static readonly JsonSerializerSettings ReadSettings = new JsonSerializerSettings { DateParseHandling = DateParseHandling.None };

        private BridgeConfig config;
        private BridgeData data;
        private bool configBroken, running, busy;
        private int issueNumber;
        private Timer pollTimer;
        private Job job;
        private string lastProblem;

        #region Config and data
        private class BridgeConfig
        {
            [JsonProperty("GitHub token (fine-grained, only this repository, permission Issues: Read and write)")]
            public string Token = "";

            [JsonProperty("Repository (owner/name)")]
            public string Repository = "Mr-Dead2/newsbroadcaster";

            [JsonProperty("Issue number (0 = the newest open issue with the title below)")]
            public int IssueNumber = 0;

            [JsonProperty("Issue title")]
            public string IssueTitle = "Test server bridge";

            [JsonProperty("GitHub users allowed to send commands (empty = only the repository owner)")]
            public List<string> AllowedUsers = new List<string>();

            [JsonProperty("Allowed commands (a line must be one of these, or one of these and its arguments; an entry ending in a dot allows every command that starts with it)")]
            public List<string> AllowedCommands = new List<string>
            {
                "news.", "nbtest.",
                "oxide.reload NewsBroadcaster", "oxide.load NewsBroadcaster", "oxide.unload NewsBroadcaster",
                "oxide.reload NewsBroadcasterTest", "oxide.load NewsBroadcasterTest", "oxide.unload NewsBroadcasterTest",
                "oxide.reload ImageLibrary", "oxide.load ImageLibrary", "oxide.unload ImageLibrary",
                "oxide.plugins", "oxide.version", "server.save"
            };

            [JsonProperty("Seconds between checks for new commands")]
            public float PollSeconds = 10f;

            [JsonProperty("Seconds of console output collected after each command")]
            public float SecondsAfterCommand = 2f;

            [JsonProperty("Ignore commands older than (minutes)")]
            public int MaxCommandAgeMinutes = 30;
        }

        private class BridgeData
        {
            public long LastCommentId;
            public string LastCommentAt = "";
            public int FoundIssue;
        }

        private class Job
        {
            public long CommentId;
            public List<string> Lines;
            public int Next;
            public float StartedAt;
            public bool Truncated;
            public readonly StringBuilder Output = new StringBuilder();
        }

        private class GitHubComment
        {
            [JsonProperty("id")] public long Id;
            [JsonProperty("body")] public string Body;
            [JsonProperty("created_at")] public string CreatedAt;
            [JsonProperty("user")] public GitHubUser User;
        }

        private class GitHubUser
        {
            [JsonProperty("login")] public string Login;
        }

        private class GitHubIssue
        {
            [JsonProperty("number")] public int Number;
            [JsonProperty("title")] public string Title;
            [JsonProperty("pull_request")] public object PullRequest;
        }

        protected override void LoadDefaultConfig() => config = new BridgeConfig();

        protected override void LoadConfig()
        {
            base.LoadConfig();
            try
            {
                config = Config.ReadObject<BridgeConfig>();
                if (config == null) throw new JsonException("the file is empty");
            }
            catch (Exception ex)
            {
                PrintError("oxide/config/NewsBroadcasterBridge.json could not be read, so the bridge stays off until it is fixed: " + ex.Message);
                config = new BridgeConfig();
                configBroken = true;
                return;
            }
            SaveConfig();
        }

        protected override void SaveConfig()
        {
            if (!configBroken) Config.WriteObject(config);
        }

        private void SaveData() => Interface.Oxide.DataFileSystem.WriteObject(DataFile, data);
        #endregion

        #region Lifecycle
        private void Init()
        {
            data = Interface.Oxide.DataFileSystem.ReadObject<BridgeData>(DataFile) ?? new BridgeData();
        }

        private void OnServerInitialized()
        {
            PrintWarning("Loaded. For TEST SERVERS ONLY: it runs console commands posted to a GitHub issue. nbbridge.status shows its state.");
            string problem = SetupProblem();
            if (problem != null)
            {
                PrintWarning("The bridge is off: " + problem);
                return;
            }
            running = true;
            issueNumber = config.IssueNumber > 0 ? config.IssueNumber : data.FoundIssue;
            Application.logMessageReceived += OnLog;
            Schedule(2f);
        }

        private void Unload()
        {
            Application.logMessageReceived -= OnLog;
            running = false;
            job = null;
            pollTimer?.Destroy();
            if (data != null) SaveData();
        }

        private string SetupProblem()
        {
            if (configBroken) return "its config file could not be read.";
            if (string.IsNullOrEmpty(config.Token)) return "no GitHub token yet. Put one in oxide/config/NewsBroadcasterBridge.json, then oxide.reload NewsBroadcasterBridge.";
            if (string.IsNullOrEmpty(config.Repository) || config.Repository.Split('/').Length != 2) return "\"Repository\" in its config must look like owner/name.";
            if (config.IssueNumber <= 0 && string.IsNullOrEmpty(config.IssueTitle)) return "its config needs an issue number or an issue title.";
            return null;
        }
        #endregion

        #region Reading the issue
        private float PollSeconds => Math.Max(5f, config.PollSeconds);

        private void Schedule(float seconds)
        {
            pollTimer?.Destroy();
            pollTimer = running ? timer.Once(Math.Max(1f, seconds), Poll) : null;
        }

        private void Poll()
        {
            pollTimer = null;
            if (!running || busy || job != null) return;
            if (issueNumber <= 0)
            {
                Request(Api + config.Repository + "/issues?state=open&per_page=50", null, OnIssues);
                return;
            }
            string since = string.IsNullOrEmpty(data.LastCommentAt)
                ? DateTime.UtcNow.AddMinutes(-Math.Max(1, config.MaxCommandAgeMinutes)).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)
                : data.LastCommentAt;
            Request(Api + config.Repository + "/issues/" + issueNumber + "/comments?per_page=100&since=" + since, null, OnComments);
        }

        private void Request(string url, string body, Action<int, string> done)
        {
            var headers = new Dictionary<string, string>
            {
                ["Authorization"] = "Bearer " + config.Token,
                ["Accept"] = "application/vnd.github+json",
                ["User-Agent"] = "NewsBroadcasterBridge",
                ["X-GitHub-Api-Version"] = "2022-11-28"
            };
            if (body != null) headers["Content-Type"] = "application/json";
            busy = true;
            webrequest.Enqueue(url, body, (code, response) =>
            {
                busy = false;
                if (running) done(code, response);
            }, this, body == null ? Oxide.Core.Libraries.RequestMethod.GET : Oxide.Core.Libraries.RequestMethod.POST, headers, 30f);
        }

        private void OnIssues(int code, string response)
        {
            if (code != 200)
            {
                Problem(code, "looking for the issue");
                Schedule(60f);
                return;
            }
            var issues = Read<List<GitHubIssue>>(response);
            if (issues != null)
            {
                foreach (var issue in issues)
                {
                    if (issue == null || issue.PullRequest != null) continue;
                    if (!string.Equals((issue.Title ?? string.Empty).Trim(), config.IssueTitle.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                    issueNumber = data.FoundIssue = issue.Number;
                    SaveData();
                    lastProblem = null;
                    Puts("Watching issue #" + issueNumber + " of " + config.Repository + " for commands.");
                    Schedule(1f);
                    return;
                }
            }
            Report("No open issue titled \"" + config.IssueTitle + "\" in " + config.Repository + " yet. Checking again every minute.");
            Schedule(60f);
        }

        private void OnComments(int code, string response)
        {
            if (code == 404 && config.IssueNumber <= 0)
            {
                issueNumber = data.FoundIssue = 0;
                SaveData();
            }
            if (code != 200)
            {
                Problem(code, "reading the issue");
                Schedule(Math.Max(60f, PollSeconds));
                return;
            }
            var comments = Read<List<GitHubComment>>(response);
            if (comments == null)
            {
                Schedule(60f);
                return;
            }
            lastProblem = null;
            comments.RemoveAll(c => c == null);
            comments.Sort((a, b) => a.Id.CompareTo(b.Id));

            var answered = new HashSet<long>();
            foreach (var c in comments)
            {
                var marker = ResultMarker.Match(c.Body ?? string.Empty);
                long id;
                if (marker.Success && long.TryParse(marker.Groups[1].Value, out id)) answered.Add(id);
            }

            foreach (var c in comments)
            {
                if (c.Id <= data.LastCommentId) continue;
                data.LastCommentId = c.Id;
                if (!string.IsNullOrEmpty(c.CreatedAt)) data.LastCommentAt = c.CreatedAt;
                SaveData();
                if (answered.Contains(c.Id)) continue;

                var lines = ParseBlock(c.Body);
                if (lines == null) continue;
                string login = c.User?.Login ?? string.Empty;
                if (!IsAllowedUser(login))
                {
                    PrintWarning("Ignored the commands in comment " + c.Id + ": GitHub user \"" + login + "\" is not allowed to send commands.");
                    continue;
                }
                DateTime created;
                if (DateTime.TryParse(c.CreatedAt, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out created)
                    && (DateTime.UtcNow - created).TotalMinutes > Math.Max(1, config.MaxCommandAgeMinutes))
                {
                    StartJob(c.Id, null, "skipped: the comment is older than " + config.MaxCommandAgeMinutes + " minutes. Post it again to run it.");
                    return;
                }
                StartJob(c.Id, lines, null);
                return;
            }
            Schedule(PollSeconds);
        }

        private static List<string> ParseBlock(string body)
        {
            if (string.IsNullOrEmpty(body)) return null;
            List<string> lines = null;
            foreach (string raw in body.Replace("\r", string.Empty).Split('\n'))
            {
                string line = raw.Trim();
                if (lines == null)
                {
                    if (string.Equals(line, BlockStart, StringComparison.OrdinalIgnoreCase)) lines = new List<string>();
                    continue;
                }
                if (line.StartsWith("```")) return lines.Count > 0 ? lines : null;
                if (line.Length > 0 && !line.StartsWith("#")) lines.Add(line);
            }
            return null;
        }

        private bool IsAllowedUser(string login)
        {
            if (string.IsNullOrEmpty(login)) return false;
            if (config.AllowedUsers == null || config.AllowedUsers.Count == 0)
                return string.Equals(login, config.Repository.Split('/')[0], StringComparison.OrdinalIgnoreCase);
            foreach (string user in config.AllowedUsers)
                if (string.Equals((user ?? string.Empty).Trim(), login, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
        #endregion

        #region Running commands
        private void StartJob(long commentId, List<string> lines, string note)
        {
            job = new Job { CommentId = commentId, Lines = lines ?? new List<string>(), StartedAt = UnityEngine.Time.realtimeSinceStartup };
            if (note != null) job.Output.Append(note).Append('\n');
            if (job.Lines.Count > MaxLines)
            {
                job.Output.Append("only the first ").Append(MaxLines).Append(" lines are run\n");
                job.Lines.RemoveRange(MaxLines, job.Lines.Count - MaxLines);
            }
            Puts("Running " + job.Lines.Count + " line(s) from comment " + commentId + ".");
            NextStep();
        }

        private void NextStep()
        {
            if (job == null || !running) return;
            if (job.Next >= job.Lines.Count)
            {
                FinishJob();
                return;
            }
            string line = job.Lines[job.Next++];
            job.Output.Append("> ").Append(line).Append('\n');
            float wait = Math.Max(0f, config.SecondsAfterCommand);
            float seconds;
            if (TryParseWait(line, out seconds))
            {
                wait = seconds;
            }
            else if (string.Equals(line, "bridge.status", StringComparison.OrdinalIgnoreCase))
            {
                job.Output.Append(Status());
                wait = 0f;
            }
            else
            {
                string refusal = Refusal(line);
                if (refusal != null)
                {
                    job.Output.Append("  refused: ").Append(refusal).Append('\n');
                    wait = 0f;
                }
                else
                {
                    if (line.StartsWith("oxide.reload", StringComparison.OrdinalIgnoreCase) || line.StartsWith("oxide.load", StringComparison.OrdinalIgnoreCase))
                        wait = Math.Max(wait, SecondsAfterReload);
                    try
                    {
                        string reply = ConsoleSystem.Run(ConsoleSystem.Option.Server.Quiet(), line);
                        if (!string.IsNullOrEmpty(reply)) AppendOutput(reply, UnityEngine.LogType.Log);
                    }
                    catch (Exception ex)
                    {
                        job.Output.Append("  exception: ").Append(ex.Message).Append('\n');
                    }
                }
            }
            if (wait > 0f) timer.Once(wait, NextStep);
            else NextStep();
        }

        private static bool TryParseWait(string line, out float seconds)
        {
            seconds = 0f;
            if (!line.StartsWith("wait", StringComparison.OrdinalIgnoreCase)) return false;
            if (line.Length > 4 && line[4] != ' ') return false;
            string rest = line.Substring(4).Trim();
            float value;
            if (!float.TryParse(rest.Length == 0 ? "5" : rest, NumberStyles.Float, CultureInfo.InvariantCulture, out value)) return false;
            seconds = Mathf.Clamp(value, 0f, MaxWaitSeconds);
            return true;
        }

        private string Refusal(string line)
        {
            if (line.IndexOf(';') >= 0) return "one command per line, without ';'";
            if (line.IndexOf(Name, StringComparison.OrdinalIgnoreCase) >= 0) return "the bridge does not reload or unload itself";
            if (config.AllowedCommands != null)
            {
                foreach (string allowed in config.AllowedCommands)
                {
                    string entry = (allowed ?? string.Empty).Trim();
                    if (entry.Length == 0) continue;
                    bool match = entry.EndsWith(".")
                        ? line.StartsWith(entry, StringComparison.OrdinalIgnoreCase)
                        : line.Equals(entry, StringComparison.OrdinalIgnoreCase) || line.StartsWith(entry + " ", StringComparison.OrdinalIgnoreCase);
                    if (match) return null;
                }
            }
            return "not in \"Allowed commands\" in oxide/config/NewsBroadcasterBridge.json";
        }

        private void OnLog(string message, string stackTrace, UnityEngine.LogType type)
        {
            if (job == null || string.IsNullOrEmpty(message) || message.StartsWith("[" + Title + "]")) return;
            AppendOutput(message, type);
            if ((type == UnityEngine.LogType.Exception || type == UnityEngine.LogType.Error) && !string.IsNullOrEmpty(stackTrace))
            {
                string[] trace = stackTrace.Replace("\r", string.Empty).Split('\n');
                AppendOutput(string.Join("\n", trace, 0, Math.Min(trace.Length, 6)), type);
            }
        }

        private void AppendOutput(string text, UnityEngine.LogType type)
        {
            if (job == null || job.Truncated) return;
            if (job.Output.Length + text.Length > MaxOutputChars)
            {
                job.Truncated = true;
                job.Output.Append("  ... (the rest of the output is cut)\n");
                return;
            }
            string prefix = type == UnityEngine.LogType.Error || type == UnityEngine.LogType.Exception || type == UnityEngine.LogType.Assert ? "  ERROR "
                : type == UnityEngine.LogType.Warning ? "  WARN  " : "  ";
            foreach (string part in text.Replace("\r", string.Empty).Split('\n'))
                if (part.Length > 0) job.Output.Append(prefix).Append(part).Append('\n');
        }

        private string Status()
        {
            var sb = new StringBuilder();
            sb.Append("  NewsBroadcaster: ").Append(Describe(NewsBroadcaster)).Append('\n');
            sb.Append("  NewsBroadcasterTest: ").Append(Describe(NewsBroadcasterTest)).Append('\n');
            sb.Append("  ImageLibrary: ").Append(Describe(ImageLibrary)).Append('\n');
            sb.Append("  players online: ").Append(BasePlayer.activePlayerList.Count).Append('\n');
            sb.Append("  server up for: ").Append(Mathf.FloorToInt(UnityEngine.Time.realtimeSinceStartup / 60f)).Append(" min\n");
            return sb.ToString();
        }

        private static string Describe(Plugin plugin) => plugin != null && plugin.IsLoaded ? "loaded, v" + plugin.Version : "not loaded";

        private void FinishJob()
        {
            var finished = job;
            job = null;
            float seconds = UnityEngine.Time.realtimeSinceStartup - finished.StartedAt;
            string output = IpAddress.Replace(finished.Output.ToString(), "x.x.x.x").Replace("```", "'''");
            var text = new StringBuilder()
                .Append("**nbbridge result for comment ").Append(finished.CommentId).Append("**, ")
                .Append(seconds.ToString("0", CultureInfo.InvariantCulture)).Append(" s, posted by the NewsBroadcasterBridge plugin on the test server\n\n````text\n")
                .Append(output.Length > 0 ? output : "(no output)\n")
                .Append("````\n");
            long commentId = finished.CommentId;
            Request(Api + config.Repository + "/issues/" + issueNumber + "/comments", JsonConvert.SerializeObject(new Dictionary<string, string> { ["body"] = text.ToString() }), (code, response) =>
            {
                if (code == 201) Puts("Posted the result of comment " + commentId + ".");
                else Problem(code, "posting the result of comment " + commentId);
                Schedule(PollSeconds);
            });
        }
        #endregion

        #region Problems and status
        private T Read<T>(string json) where T : class
        {
            try
            {
                return JsonConvert.DeserializeObject<T>(json ?? string.Empty, ReadSettings);
            }
            catch (Exception ex)
            {
                Report("GitHub sent an answer the bridge could not read: " + ex.Message);
                return null;
            }
        }

        private void Problem(int code, string doing)
        {
            string why;
            switch (code)
            {
                case 0: why = "no answer from api.github.com (can this server reach the internet?)"; break;
                case 401: why = "GitHub says the token is wrong or has expired"; break;
                case 403: why = "GitHub refused it: the token may lack \"Issues: Read and write\" on this repository, or the rate limit was hit"; break;
                case 404: why = "GitHub can't find the repository or the issue, or the token has no access to it"; break;
                default: why = "GitHub answered " + code; break;
            }
            Report("Problem while " + doing + ": " + why + ".");
        }

        private void Report(string message)
        {
            if (message == lastProblem) return;
            lastProblem = message;
            PrintWarning(message);
        }

        [ConsoleCommand("nbbridge.status")]
        private void CmdStatus(ConsoleSystem.Arg arg)
        {
            if (arg.Connection != null && !arg.IsAdmin) return;
            string problem = SetupProblem();
            if (problem != null)
            {
                SendReply(arg, "nbbridge: off. " + problem);
                return;
            }
            string issue = issueNumber > 0 ? "issue #" + issueNumber : "no issue found yet (looking for the title \"" + config.IssueTitle + "\")";
            SendReply(arg, "nbbridge: on. " + config.Repository + ", " + issue + ", last comment read: " + data.LastCommentId
                + (job != null ? ", running commands now" : ", waiting for commands")
                + (lastProblem != null ? ". Last problem: " + lastProblem : "."));
        }
        #endregion
    }
}
