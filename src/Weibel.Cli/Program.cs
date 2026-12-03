using System.CommandLine;

// Commands follow with their tasks: check (0.2), brief, resume and runs (2.6).
var root = new RootCommand(
    "Weibel: Briefing und Anreiseplan für einen Termin im Bundeshaus, mit Faktencheck und Freigabe.");

return await root.Parse(args).InvokeAsync();
