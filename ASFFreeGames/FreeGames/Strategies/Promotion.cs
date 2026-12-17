using System;
using System.Globalization;
using SteamKit2;

namespace Maxisoft.ASF.FreeGames.Strategies;

internal readonly record struct Promotion(long Start, long End, uint ExcludedOwner) {
    internal static Promotion Read(KeyValue data) {
        long Field(string name) {
            foreach (var section in new[] { data, data["extended"], data["promotion"] }) {
                if (long.TryParse(section[name].Value, NumberStyles.None, CultureInfo.InvariantCulture, out long value)
                    && value > 0) return value;
            }
            return 0;
        }
        long Timestamp(string name) => Field(name) is >= 946684800 and <= 253402300799 and var time ? time : 0;
        long excluded = Field("dontgrantifappidowned");
        long start = Timestamp("starttime"), end = Timestamp("expirytime");
        if (end > 0 && end <= start) start = end = 0;
        return new(start, end, excluded <= uint.MaxValue ? (uint)excluded : 0);
    }

    // Public SteamDB /sub/<id>/ snapshots, 2026-12-17. Only fill missing dates
    // for the original promotion. A new Steam time window always takes priority.
    internal Promotion WithHistory(uint id) {
        if (Start != 0 || End != 0) return this;
        return id switch {
            1963242 or 1963238 => this with { Start = 1796986800, End = 1797159600 },
            1929633 => this with { Start = 1796839200, End = 1797012000 },
            _ => this
        };
    }

    internal string? Skip(long now, Func<uint, bool> owns) {
        if (End > 0 && now >= End) return $"expired {DateTimeOffset.FromUnixTimeSeconds(End):u}";
        if (Start > now) return $"not started until {DateTimeOffset.FromUnixTimeSeconds(Start):u}";
        if (ExcludedOwner > 0 && owns(ExcludedOwner)) return $"excluded because a/{ExcludedOwner} is owned";
        return null;
    }
}
