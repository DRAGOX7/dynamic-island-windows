using System;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using DynamicIsland.Services;

namespace DynamicIsland
{
    public partial class MainWindow
    {
        // ------------------------------------------------------------------ long jobs: copies, installers, your scripts

        JobWatcher _jobs;

        void InitJobs()
        {
            _jobs = new JobWatcher(Dispatcher);
            _jobs.Changed += () => { if (_mode == Mode.Job) UpdateJob(); UpdateMode(); };
            _jobs.Finished += OnJobFinished;
            if (_agents != null) _agents.JobReported += OnJobReported;
            if (_settings.ShowJobs) _jobs.Start();
        }

        bool JobOn => _settings.ShowJobs && _jobs?.Current != null;

        void UpdateJob()
        {
            if (_jobs?.Current is not { } j) { UpdateMode(); return; }
            int n = _jobs.Jobs.Count;
            FillNotice("\uE895", "Blue", j.Title, (n > 1 ? $"{n} jobs · " : "") + j.Detail);
            NoticeIcon.Visibility = Visibility.Collapsed;
            NoticeLoad.Arrow = false;
            NoticeLoad.Done = false;
            NoticeLoad.Fraction = j.Fraction;
            NoticeLoad.Visibility = Visibility.Visible;
            if (Thin(_mode)) DrawLine();
        }

        /// <summary>Ended: done in green; a failed script in red. One that was stopped part way says nothing.</summary>
        void OnJobFinished(Job j, bool complete)
        {
            if (!_settings.ShowJobs) return;
            if (j.Failed) { ShowNotice("\uE711", "Red", j.Title, "Failed", 6); return; }
            if (!complete) return;
            string title = j.Kind == "files" ? Finished(j.Title) : j.Title;
            ShowNotice("\uE73E", "Green", title, j.Kind == "install" ? "Finished" : "Done", 4);
        }

        static string Finished(string title)
        {
            var m = Regex.Match(title, @"^(Copying|Moving|Deleting|Recycling|Extracting|Compressing|Restoring|Emptying)\b(.*)$");
            if (!m.Success) return title;
            string done = m.Groups[1].Value switch
            {
                "Copying" => "Copied", "Moving" => "Moved", "Deleting" => "Deleted", "Recycling" => "Recycled",
                "Extracting" => "Extracted", "Compressing" => "Compressed", "Restoring" => "Restored", _ => "Emptied",
            };
            return done + m.Groups[2].Value;
        }

        void OnJobReported(JsonElement e)
        {
            if (_jobs == null) return;
            static string S(JsonElement e, string n) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            double? p = e.ValueKind == JsonValueKind.Object && e.TryGetProperty("progress", out var pv) && pv.ValueKind == JsonValueKind.Number ? pv.GetDouble() : null;
            _jobs.Report(S(e, "id"), S(e, "title"), p, S(e, "detail"), (S(e, "state") ?? "running").ToLowerInvariant());
        }
    }
}
