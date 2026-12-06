# Demo of a run with approval (Task 5.2): `vhs docs/demo.tape` in the repository root, on Windows with PowerShell.
# Needs vhs, ffmpeg and ttyd, the logged-in Claude Code CLI (backend claude-code), Parlament-RAG on :8000 and
# Perron on :8080. One run costs about 0.6 to 1 USD of the Claude subscription.
# The run stops at the approval with «später» [s] and continues with `weibel resume`, where it is approved [f].
# The wait for research, travel, author and fact check (about 1 to 2 minutes) is cut out with Hide/Show.

Output docs/images/weibel-demo.gif

Set Shell "powershell"
Set FontSize 15
Set Width 1400
Set Height 820
Set Padding 16
Set TypingSpeed 35ms
Set Theme "Builtin Dark"

Hide
Type "function prompt { '> ' }; [Console]::OutputEncoding = [Text.Encoding]::UTF8"
Enter
Type "$env:WEIBEL_LLM_BACKEND = 'claude-code'; $env:WEIBEL_DATA_DIR = 'data/demo'; $env:WEIBEL_MCP_TIMEOUT_SECONDS = '60'"
Enter
Type "$env:PARLAMENT_MCP_URL = 'http://127.0.0.1:8000/mcp'; $env:PERRON_MCP_URL = 'http://127.0.0.1:8080/mcp'; $env:OTEL_EXPORTER_OTLP_ENDPOINT = 'http://127.0.0.1:4317'"
Enter
Type "dotnet build src/Weibel.Cli -c Release -v q -nologo | Out-Null; function weibel { dotnet run --project src/Weibel.Cli -c Release --no-build -- @args }"
Enter
Wait@5m />$/
Type "Clear-Host"
Enter
Show

Type 'weibel brief --date 2027-03-02 --time 10:00 --from "Muri bei Bern" --topic "Ausbau Bahninfrastruktur"'
Sleep 500ms
Enter
Sleep 7s

Hide
Wait+Line@6m /Freigeben \[f\]/
Show
Sleep 8s
Type "s"
Sleep 600ms
Enter
Wait+Line@1m />$/
Sleep 3s

Hide
Type "Clear-Host; $id = (Get-ChildItem data/demo/runs -Directory | Sort-Object LastWriteTime)[-1].Name"
Enter
Show
Type "weibel runs"
Sleep 300ms
Enter
Wait+Line@1m />$/
Sleep 3s
Type "weibel resume $id"
Sleep 300ms
Enter
Wait+Line@1m /Freigeben \[f\]/
Sleep 8s
Type "f"
Sleep 600ms
Enter
Wait+Line@1m />$/
Sleep 4s

Hide
Type "Clear-Host; $run = Join-Path data/demo/runs $id"
Enter
Show
Type "Get-Content $run/briefing.md -Encoding UTF8 -TotalCount 14"
Sleep 300ms
Enter
Sleep 8s
Type "Get-Content $run/anreise.ics | Select-String '^(SUMMARY|DTSTART;|DTEND;)'"
Sleep 300ms
Enter
Sleep 6s
