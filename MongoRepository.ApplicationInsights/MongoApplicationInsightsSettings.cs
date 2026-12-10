using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace MongoRepository;

[ExcludeFromCodeCoverage]
public class MongoApplicationInsightsSettings
{
    public HashSet<string> FilteredCommands { get; set; } =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "buildInfo",
            "getLastError",
            "isMaster",
            "ping",
            "saslStart",
            "saslContinue",
        };

    public TimeSpan MaxQueryTime { get; set; } = new TimeSpan(4, 0, 0);

    public bool EnableMongoCommandTextInstrumentation { get; set; } = false;

    public bool EnableDebugMode { get; set; } = false;
}
