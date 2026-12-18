# Plan 004 – Benutzerkonten (IAM), eigener API-Schlüssel und Modellwahl

Gehört zu `spec.md` in diesem Ordner. Was in den Plänen 001 bis 003 steht, gilt weiter, solange dieser Plan nichts anderes sagt.

## 1. Vorgehen

1. **Zuerst messen (Task 0.1):** Smoke-Eval mit Haiku 5.5, Sonnet 5.5 und Opus 5.5 über das Abo. Das Ergebnis begründet die Texte bei der Modellwahl (AK-4.2) und zeigt, ob Haiku die Prüfungen besteht. Kosten vorher mit `--dry-run` schätzen und bestätigen lassen.
2. **Dann die Grundlage:** Betriebsarten, Datenbank, Identity, Anmeldung, Verwaltung (Phase 0).
3. **Dann Schlüssel, Modell und Briefings pro Person** (Phase 1).
4. **Dann Sicherheit und Barrierefreiheit prüfen** (Phase 2), zuletzt README und Bilder (Phase 3).

Für die Entwicklung gilt weiter: LLM-Aufrufe nur über das Abo (Betriebsart `local`) oder gegen Fakes. Claude sieht, liest und speichert nie einen echten API-Schlüssel; einen echten Durchgang mit eigenem Schlüssel macht Sandro selbst im Browser.

## 2. Betriebsarten

`WEIBEL_WEB_AUTH` wählt die Betriebsart der Web-UI:

| Betriebsart | Anmeldung | Backend und Modell | Briefings | Wo |
|---|---|---|---|---|
| `local` | keine | aus `.env` wie in Spec 003 (`claude-code` oder `api`, `WEIBEL_MODEL_*`) | alle sichtbar | nur `127.0.0.1`; Standard bei `dotnet run` (`LocalDefaults`) |
| `accounts` | Konto (Identity) | `api` mit dem Schlüssel der Person, ein Modell für alle Rollen | nur eigene | Standard im Container `weibel-web` |

- Ohne gesetzte Variable gilt `local` mit `WEIBEL_WEB_LOCAL_DEFAULTS`, sonst `accounts`. Ein ungültiger Wert verhindert den Start mit einer Meldung.
- `local` an einer anderen Adresse als `127.0.0.1` verhindert den Start (AK-7.1). Die bestehende Prüfung der Bindung (`LoopbackGuard`) bleibt für beide Betriebsarten.
- In `accounts` prüft die Startbereitschaft das Sprachmodell pro Person (AK-5.2). `/health` meldet das Sprachmodell dann als `Healthy` mit der Beschreibung «pro Person», damit der Container ohne Claude-Code-CLI `Healthy` wird, sobald beide Server erreichbar sind. `/health` bleibt ohne Anmeldung und enthält keine Daten von Personen.

## 3. Konten und Anmeldung

### Datenhaltung

- **ASP.NET Core Identity** mit **EF Core und SQLite**, Datei `weibel.db` im Datenordner (`WEIBEL_DATA_DIR`, im Container das Volume `weibel-data`). Pakete: `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, `Microsoft.EntityFrameworkCore.Sqlite`, `Microsoft.EntityFrameworkCore.Design` (nur für Migrationen), Versionen fixiert in `Directory.Packages.props`. Vor der Umsetzung die aktuelle Doku zu Identity in Blazor Web Apps (.NET 10) prüfen.
- **Migrationen** liegen im Projekt `Weibel.Web` und werden beim Start angewendet (`Database.MigrateAsync`). Ein Test prüft, dass das Modell keine ausstehenden Änderungen hat.
- **`WeibelUser : IdentityUser`** mit zusätzlichen Feldern: `ApiKeyProtected` (verschlüsselt, Abschnitt 4), `ApiKeyHint` (letzte vier Zeichen), `ApiKeyCheckedAt`, `Model` (Standard `claude-sonnet-5-5`), `MaxCostUsd` (leer = Server-Standard), `MustChangePassword`, `CreatedAt`, `LastSignInAt`.
- **Rollen:** `Administrator` und `Benutzer` (Identity-Rollen), beim Start angelegt.

### Anmeldung und Sitzung

- Anmeldung über Identity mit Cookie: `HttpOnly`, `SameSite=Strict`, `Secure`, sobald die Anfrage HTTPS ist (lokal HTTP an `127.0.0.1`), Gültigkeit 8 Stunden gleitend, Name `__Host-weibel` bei HTTPS, sonst `weibel-auth`.
- Die Seiten Anmelden, Abmelden, Ersteinrichtung und Passwort ändern sind statisch gerenderte Razor-Komponenten mit Formular-POST (Identity setzt Cookies nur ausserhalb der interaktiven Verbindung). Die übrigen Seiten bleiben Interactive Server; `AuthenticationStateProvider` mit Revalidierung alle 5 Minuten und bei jedem Seitenaufruf über den Security-Stamp (AK-2.3).
- **Sperre:** `MaxFailedAccessAttempts = 5`, `DefaultLockoutTimeSpan = 15 min` (AK-1.2). Zusätzlich Rate-Limit (`Microsoft.AspNetCore.RateLimiting`, im Framework) auf dem POST der Anmeldung: 10 Versuche pro Minute und Adresse.
- **Passwortregeln:** mindestens 12 Zeichen, keine weiteren Zeichenklassen (NIST SP 800-63B); Hash mit dem Standard von Identity (PBKDF2).
- **Ersteinrichtung** `/einrichtung`: nur solange kein Konto existiert; legt das erste Konto mit Rolle Administrator an. Der Zugriff ist auf Anfragen von `127.0.0.1` begrenzt; ein Rennen zweier Anfragen verhindert eine Sperre im Speicher plus eine erneute Prüfung in der Transaktion.
- **Einmal-Passwort** (AK-2.2, AK-2.4): 20 Zeichen aus einem Alphabet ohne verwechselbare Zeichen, mit `RandomNumberGenerator`; `MustChangePassword = true`. Nach der Anmeldung führt jede Seite auf «Passwort festlegen», bis ein eigenes Passwort gesetzt ist.
- **Sperren** setzt `LockoutEnd` auf unbegrenzt und erneuert den Security-Stamp; laufende Briefings der Person werden über den `RunCoordinator` abgebrochen.
- **Löschen** entfernt das Konto, seinen Schlüssel und den Ordner jedes Briefings mit `owner` = Konto (AK-2.5). Laufende Briefings werden vorher abgebrochen.

### Zwei-Faktor-Anmeldung (US-8)

- Eingebaut in Identity: Authenticator-Schlüssel (`ResetAuthenticatorKeyAsync`, `GetAuthenticatorKeyAsync`), Prüfung mit `VerifyTwoFactorTokenAsync`, Anmeldung mit `TwoFactorAuthenticatorSignInAsync` und `TwoFactorRecoveryCodeSignInAsync`, 10 Wiederherstellungscodes (`GenerateNewTwoFactorRecoveryCodesAsync`). Kein eigener Code für TOTP.
- QR-Code serverseitig als SVG mit **QRCoder** (MIT, ohne JavaScript, passt zur CSP), Inhalt `otpauth://totp/Weibel:<E-Mail>?secret=…&issuer=Weibel&digits=6`. Der Schlüssel steht zusätzlich als Text in Vierergruppen daneben.
- Seiten: `/konto/zwei-faktor` (einrichten, ausschalten, neue Codes; interaktiv) und `/konto/anmelden/code` (Code nach dem Passwort; statisch, Option «Wiederherstellungscode verwenden»).
- Administratoren setzen sie mit `SetTwoFactorEnabledAsync(false)` und `ResetAuthenticatorKeyAsync` zurück; der Security-Stamp wird erneuert.
- Der Authenticator-Schlüssel liegt in der Identity-Tabelle `AspNetUserTokens`; er wird wie der API-Schlüssel mit Data Protection verschlüsselt (eigener `ILookupProtector`, `ProtectPersonalData` für Tokens), damit eine Kopie der Datenbank allein nicht genügt.

### Autorisierung

- Richtlinien: `Angemeldet` (Fallback-Policy für alle Endpunkte ausser den freigegebenen) und `Administrator`. `/health`, `/konto/anmelden`, `/einrichtung`, `_framework`, `css`, `fonts`, `js` sind `AllowAnonymous`.
- Fremde Ressourcen ergeben 404, nicht 403 (AK-2.7, AK-6.2), damit nichts über ihre Existenz verraten wird.
- In der Betriebsart `local` sind Authentifizierung und Autorisierung nicht registriert; alle Seiten verhalten sich wie in Spec 003.

- Umsetzung (Task 0.2): `WEIBEL_WEB_AUTH` in `WebAuth` (Standard `local` mit `WEIBEL_WEB_LOCAL_DEFAULTS`, sonst `accounts`), geprüft in `WebSettings`; `local` verlangt Loopback auch im Container (`LoopbackGuard.CheckLocalMode`). In `accounts`: `WeibelDbContext` mit `WeibelUser` (alle Felder dieses Abschnitts), Migration `InitialAccounts` in `src/Weibel.Web/Accounts/Migrations`, `dotnet-ef` als lokales Werkzeug in `dotnet-tools.json` im Hauptordner (Standardort von .NET 10); beim Start `MigrateAsync` und die Rollen (`AccountStore.InitializeAsync`). Ohne `IdentitySchemaVersions.Version3` (Passkeys sind kein Ziel). Schlüsselring in `keys/` des Datenordners, Anwendungsname `Weibel`, unter Windows mit DPAPI, in `accounts` und im Container. `/health` meldet das Sprachmodell in `accounts` als `Healthy` «pro Person». Logs von EF Core erst ab `Warning`.
- Umsetzung (Task 0.3): Seiten in `src/Weibel.Web/Components/Account/` (`/konto/anmelden`, `/einrichtung`, `/konto/passwort` statisch; `/konto` interaktiv, vorerst E-Mail-Adresse und «Passwort ändern»), Logik in `AccountService` (scoped, nur in `accounts`; die Seiten führen in `local` auf `/`). Identity mit `AddSignInManager`, `AddDefaultTokenProviders`, deutschen Meldungen (`GermanIdentityErrors`) und `AccountClaims` (Claim «Passwort festlegen»). Security-Stamp bei jeder Anfrage (`ValidationInterval = 0`), in der interaktiven Verbindung alle 5 Minuten (`RevalidatingAccountState`); verliert die Verbindung ihr Konto, lädt der Kopf die Seite neu. `AccountPipeline`: Rate-Limit (globaler Limiter nur für POST auf Anmeldung und Ersteinrichtung), Weiterleitung auf «Passwort festlegen», Abmelden als POST mit Antiforgery-Prüfung. Spans in der Quelle `Weibel.Accounts` mit `weibel.account` (16 Hex-Zeichen von SHA-256 der Konto-Id). Passwörter gehen nach einem Fehler nie zurück in die Seite. Nebenbei: «Läufe» und «Neuer Lauf» in Fehlerseite, «Nicht gefunden» und Verbindungsmeldung nach dem Glossar ersetzt (anonyme Personen sehen diese Seiten jetzt).
- Umsetzung (Task 0.4): `AccountAdmin` (Singleton, ein Scope pro Aktion, ein Schloss im Speicher um alle Änderungen) prüft bei jeder Aktion in der Datenbank, dass die handelnde Person Administrator und nicht gesperrt ist, und lehnt Aktionen auf das eigene Konto ab. Damit kann der letzte aktive Administrator gar nicht getroffen werden (AK-2.6); die Prüfung «letzter aktiver Administrator» bleibt als zweite Sicherung. Sperren durch Administratoren setzt `LockoutEnd` auf `DateTimeOffset.MaxValue` und erneuert den Security-Stamp; eine Sperre nach Fehlversuchen erscheint als «gesperrt bis 10:15». Einmal-Passwort: 20 Zeichen aus dem Alphabet des Einrichtungscodes in Vierergruppen (`OneTimePassword`). Seite `/verwaltung` (interaktiv) mit `Navigation.NotFound()` statt `[Authorize]`, das in `local` den Start verhindern würde. Spans mit `weibel.account` und `weibel.actor`.
- Umsetzung (Task 0.5): Identity mit `AuthenticatorTokenProvider` (TOTP, ±2 Zeitschritte) und `TwoFactorAuthenticatorSignInAsync` bzw. `TwoFactorRecoveryCodeSignInAsync`; kein «Gerät merken». `ProtectedUserStore` verschlüsselt Authenticator-Schlüssel und Wiederherstellungscodes mit Data Protection (Zweck `Weibel.Identity.Tokens`), keine Migration. QR-Code mit QRCoder 1.9.0 (nur die Module, das SVG baut `AuthenticatorQr` selbst, ohne System.Drawing) als `data:`-Bild, das die CSP schon erlaubt; daneben der Schlüssel in Vierergruppen. `/konto/zwei-faktor` und `/konto/anmelden/code` sind statisch; nach jeder Änderung erneuert `RefreshSignInAsync` das Cookie. Ausschalten und Zurücksetzen entfernen Schlüssel und Codes; ein angefangener Schlüssel bleibt beim Neuladen sichtbar. Rate-Limit auch auf `/konto/anmelden/code`. Spans `account.two_factor_enabled`, `account.two_factor_disabled`, `account.recovery_codes`, `account.two_factor_reset`.
- Umsetzung (Task 1.1): `ApiKeyCheck` mit `AnthropicClient` des SDK (12.53.0, transitiv) und einem `HttpClient` der Factory (`anthropic`), `Models.List` mit `Paginate`, 10 Sekunden, ohne Wiederholungen; Modelle zählen auch mit Datum am Ende (`claude-sonnet-5-5-2026…`). Ergebnisse aus den Exceptions des SDK (401, 403, sonst «nicht erreichbar»). `ApiKeyStore` (Singleton, ein Scope pro Aktion) speichert nur gültige Schlüssel, ohne Leerzeichen, mit `IDataProtector` (`Weibel.ApiKey.v1`), den letzten vier Zeichen und dem Datum; ein fehlgeschlagener Ersatz lässt den bisherigen Schlüssel stehen. Karte `ApiKeyCard` auf `/konto`. `SecretRedaction` (Weibel.Core) mit `SecretRedactionProcessor` vor dem Exporter für Tags, Statusbeschreibung und Namen der Spans; Events eines Spans lassen sich in .NET nicht ändern, Weibel schreibt dort keine Schlüssel hinein. Logs der Web-UI nur über `RedactingConsoleFormatter`. Spans `account.api_key_saved`, `account.api_key_deleted`, `account.api_key_rejected` (mit `weibel.outcome`). In Tests lehnt der Client `anthropic` jede Anfrage ab, ausser ein Test setzt eine Fake-Antwort.
- Umsetzung (Task 1.2): `WEIBEL_WEB_MAX_COST_USD_LIMIT` in `WebOptions` (0.10 bis 50, Standard 5.00). Die Modellliste heisst `WeibelModels` (aus Task 1.1, statt `WebModels`), mit den Texten aus `docs/modellvergleich-004.md`, `MinimumCostUsd` und `Normalize`. `AccountSettings` (Singleton, ein Scope pro Aktion) liefert Modell und Kostenlimit (ohne eigenen Wert das Limit des Servers, höchstens die Obergrenze) und speichert nur gültige Kombinationen; dieselbe Prüfung gilt beim Start im Formular. Karte `ModelCard` auf `/konto` mit drei Auswahlkarten; das Kostenlimit ist ein Textfeld, das Punkt und Komma liest. Fehler stehen auch im `EditContext`, damit das Feld `aria-invalid` trägt. Im Formular «Neues Briefing» nur in `accounts` die Auswahlliste «Modell» unter «Weitere Angaben» (`NewRunForm.Model`); an den `RunCoordinator` geht sie erst mit Task 1.3, zusammen mit Schlüssel und Kostenlimit. Span `account.settings_changed` mit `weibel.model`.
- Umsetzung (Task 1.3): `PersonalRuns` (nur in `accounts`) liest Schlüssel, Modell und Kostenlimit einer Person und leitet die Konfiguration des Briefings ab (`Llm` = api mit dem Schlüssel, alle Rollen mit dem Modell, `Budget.MaxCostUsd` = Kostenlimit, die übrigen Werte des Servers). `RunLauncher.ForAccount` gibt dafür einen Launcher mit derselben Uhr, denselben MCP-Clients und, in Tests, denselben Fake-Modellen zurück; er schreibt `owner` und `model` in `run.json` und `weibel.model` an den Root-Span. Der `RunCoordinator` prüft in `accounts` statt der Bereitschaft des Server-Modells den Schlüssel der Person (`StartOutcome.NoModel` mit Meldung), zählt Briefings pro Person (`BusyOwn`) und setzt mit Modell und Owner aus `run.json` fort (`DecideOutcome.NoKey`, wenn der Schlüssel fehlt oder das Briefing keinen Owner hat). `CancelOwnedBy` bricht beim Sperren die laufenden Briefings ab («Abgebrochen: Konto gesperrt.»). `LlmFailures.Classify` (Weibel.Core) ordnet die Ausnahmen des SDK nach Status ein; der Runner speichert die Kategorie als `llm_failure` und filtert `message` mit `SecretRedaction`. Getestet mit echten Ausnahmen des SDK gegen Fake-Antworten.
- Umsetzung (Task 1.4): `RunScope` sagt, wessen Briefings eine Person sieht: ohne Konten alle, mit Konten nur die mit ihrer Id als `owner`; Briefings ohne `owner` sieht dann niemand. Die Id kommt aus der Anmeldung (`AuthenticationState` bzw. `HttpContext.User`), nie aus Adresse oder Formular. `RunOverview.ListAsync` und `LoadAsync`, `RunCoordinator.DecideAsync` und `Cancel` sowie der Download-Endpunkt nehmen den Bereich entgegen; ein fremdes Briefing verhält sich wie ein unbekanntes (`NotWaiting`, `false`, 404). `RunView` trägt den `owner`, damit die Seite eines eigenen Briefings auch vor dem ersten `run.json` erscheint. Die Seite `/runs/{id}` setzt für ein fremdes oder unbekanntes Briefing beim ersten Laden 404; Blazor überlässt eine 404-Antwort in .NET 10 den Statuscode-Seiten, darum zeigt `/not-found` für eine ursprüngliche Adresse `/runs/<id>` denselben Text «Briefing nicht gefunden» wie die Seite selbst. `RunCoordinator.DeleteOwnedAsync` bricht beim Löschen eines Kontos dessen Briefings in Arbeit ab, wartet bis zu 30 Sekunden auf ihr Ende und löscht danach alle Ordner mit diesem `owner`; einen Ordner, den ein anderer Prozess hält, lässt er stehen und meldet die Zahl.
- Umsetzung (Task 3.1): README-Abschnitt «Konten und eigener Schlüssel» mit vier Bildern aus `ScreenshotTests` (Konto, Verwaltung, Zwei-Faktor, Anmelden; Testdaten), den Betriebsarten, den ersten Schritten im Container, dem Modellvergleich in Kurzform und der Sicherung des Datenordners. Sicherung und Rücksicherung des Volumes sind im Container gegen die Mocks geprüft (Konto angelegt, Volume gesichert, gelöscht, zurückgesichert; danach führt die Anmeldung mit dem bisherigen Passwort zum Code der Zwei-Faktor-Anmeldung). `CLAUDE.md` nennt Spec 004 als abgeschlossen.
- Abnahme (Task 2.2): Sandro hat die Gestaltung der neuen Seiten nach der Korrekturrunde mit dem Merge von PR #61 abgenommen (18.12.2026).
- Umsetzung (Task 2.2): `AccountWalkTests` geht die Seiten der Konten in Chromium auf 1280 Pixeln (Tastatur) und 360 Pixeln (Touch) durch, mit axe, ohne seitliches Scrollen und mit Tastaturprüfung auf jeder Seite; `ScreenshotTests.The_account_pages` erzeugt 32 Fotos zur Abnahme. Der Durchgang fand zwei Fehler: «Zwei-Faktor einschalten» ging im Browser nie, weil das Codefeld unter dem Namen `Value.Code` statt `Confirm.Code` geschickt wurde (die HTTP-Tests schickten den richtigen Namen selbst; der Testclient prüft jetzt jedes Feld gegen das gerenderte Formular), und der Kopf mit Konto ragte auf dem Telefon über 360 Pixel (die Adresse steht dort jetzt auf eigener Zeile; die Prüfung misst gegen die Breite des Bildschirms, weil der Browser auf dem Telefon die Seite verkleinert). Befunde der Sichtprüfung, alle umgesetzt (Rückmeldung Sandro: «alle wie du empfiehlst»): ohne Schlüssel ist «Speichern» beim Modell ein Nebenknopf (eine Hauptaktion pro Seite), Konto, Zwei-Faktor und Verwaltung stehen links und gleich breit, der Schlüssel für die App steht in Grossbuchstaben, «Empfohlen» steht bei Sonnet nur noch als Abzeichen, der Hinweis zum Kostenlimit ist kürzer.
- Umsetzung (Task 2.1): Die Prüfliste ist in `docs/sicherheit-004.md` abgearbeitet, jeder Punkt mit Tests oder Begründung; `SecurityReviewTests` prüft, dass jeder Bereich der Prüfliste dort vorkommt und jeder genannte Test existiert. Neue Tests in `SecurityTests`: Passwortoptionen und Hash mit Salt, neue Sitzung bei jeder Anmeldung, Antiforgery auf allen Formularen der Konten, Toleranz der Codes, Rate-Limit für «Passwort ändern» und «Zwei-Faktor», Sicherheits-Header auf allen neuen Seiten. Befund 1 (unbegrenztes Raten des bisherigen Passworts oder eines Codes mit einer übernommenen Sitzung) ist behoben: Das Rate-Limit gilt auch für POST auf `/konto/passwort` und `/konto/zwei-faktor`. Befund 2 (Schlüsselring unverschlüsselt im Datenordner) ist begründet und steht unter «Offene Fragen».

## 4. API-Schlüssel

- **Verschlüsselung:** ASP.NET Core Data Protection, `IDataProtector` mit dem Zweck `Weibel.ApiKey.v1`. Der Schlüsselring liegt in `keys/` im Datenordner (`PersistKeysToFileSystem`), Anwendungsname `Weibel`. Unter Windows zusätzlich mit DPAPI geschützt; im Container ohne zusätzlichen Schutz, darum gehört der Datenordner nur dem Container-User. Geht der Schlüsselring verloren, sind gespeicherte API-Schlüssel nicht mehr lesbar: Die Web-UI meldet dann «Bitte API-Schlüssel neu hinterlegen» statt eines Fehlers.
- **Prüfung** (AK-3.1, AK-3.2): `IApiKeyCheck` ruft mit dem Schlüssel die Liste der Modelle ab (`GET /v1/models`, kostet keine Tokens), über das Anthropic-SDK, das `Microsoft.Agents.AI.Anthropic` mitbringt (vorher Doku des SDK prüfen), mit einem `HttpClient` aus der Factory, Zeitlimit 10 Sekunden. Ergebnisse: gültig, 401 ungültig, 403 keine Berechtigung, Modell fehlt in der Liste, nicht erreichbar oder 5xx. Tests ersetzen den `HttpMessageHandler`.
- **Anzeige:** nur `sk-ant-…abcd` (letzte vier Zeichen) und das Datum der letzten Prüfung. Das Eingabefeld ist `type=password` mit `autocomplete=off`; nach dem Speichern wird es geleert.
- **Verwendung:** Der Schlüssel wird erst beim Start oder Fortsetzen eines Briefings entschlüsselt, an die abgeleitete Konfiguration des Briefings übergeben (Abschnitt 5) und nirgends zwischengespeichert. `AnthropicClient` erhält ihn direkt.
- **Nie ausgeben** (AK-3.5): Ein Filter für Logs und Spans ersetzt Zeichenfolgen der Form `sk-ant-[A-Za-z0-9_-]{8,}` durch `sk-ant-***`, als zweite Sicherung. Fehlermeldungen des SDK werden vor dem Speichern in `run.json` durch denselben Filter geschickt.

## 5. Modell, Kostenlimit und Briefings mit eigenem Schlüssel

- **Modelle:** feste Liste in `WebModels`: `claude-haiku-5-5` («Haiku 5.5»), `claude-sonnet-5-5` («Sonnet 5.5», Standard), `claude-opus-5-5` («Opus 5.5»). Preise kommen aus der bestehenden Tabelle `ModelPrices` (Spec 001, alle drei sind eingebaut). Ein unbekannter Wert in der Datenbank fällt auf Sonnet 5.5 zurück.
- **Texte zur Modellwahl** (AK-4.2) entstehen in Task 0.1 aus dem Modellvergleich, z. B. «Haiku 5.5: am günstigsten, etwa 0.10 USD pro Briefing; prüft weniger gründlich.» Die Zahlen stehen mit Datum in `docs/modellvergleich-004.md`.
- **Abgeleitete Konfiguration pro Briefing:** Der `RunCoordinator` baut in `accounts` aus der `WeibelConfiguration` des Servers eine Kopie mit `Llm.Kind = Api`, `Llm.ApiKey` = Schlüssel der Person, allen Rollenmodellen = gewähltes Modell und `Budget.MaxCostUsd` = Kostenlimit der Person, und übergibt sie dem `RunLauncher`. Workflow, Agenten und Budgetprüfung bleiben unverändert.
- **`run.json`** erhält `owner` (Id des Kontos, leer bei CLI, Evals und `local`) und `model`. Beim Fortsetzen liest der `RunCoordinator` das Modell aus `run.json` (AK-4.5) und den aktuellen Schlüssel aus dem Konto. Fehlt der Schlüssel, bleibt das Briefing bei «wartet auf dich», und die Seite sagt, was zu tun ist.
- **Kostenlimit** (AK-4.6): `WEIBEL_WEB_MAX_COST_USD_LIMIT` (Standard 5.00) ist die Obergrenze für die Einstellung im Konto; Untergrenze 0.10 USD.
- **Fehler von Anthropic** (AK-5.3): Der `RunCoordinator` ordnet die Ausnahmen des SDK nach Status und Fehlertyp zu: 401 `authentication_error`, 403 `permission_error`, 400 mit Hinweis auf Guthaben, 429 `rate_limit_error`, 529 `overloaded_error`. Die Texte kommen in `RunPageText`.
- **Pro Person höchstens ein Briefing in Arbeit** (AK-5.4): Der `RunCoordinator` zählt aktive Briefings pro `owner` zusätzlich zur globalen Höchstzahl.

## 6. Briefings pro Person

- `RunStore.ListAsync` und das Laden einzelner Briefings bekommen in der Web-UI einen Filter `owner`. `RunOverview`, `WaitingCount`, `RecentRuns`, die Seite `/runs/{id}`, `RunFiles` und alle Aktionen des `RunCoordinator` prüfen den Besitz; ein fremdes Briefing verhält sich wie ein unbekanntes (AK-6.2).
- Die Id der Person kommt aus dem `AuthenticationState` der Verbindung, nie aus der Adresse oder einem Formularfeld.
- In `local` ist der Filter leer: alle Briefings wie bisher (AK-7.1).

## 7. Seiten und Sprache

| Adresse | Seite | Render-Modus |
|---|---|---|
| `/konto/anmelden` | Anmelden | statisch (SSR) |
| `/konto/anmelden/code` | Code der Authenticator-App oder Wiederherstellungscode | statisch (SSR) |
| `/konto/zwei-faktor` | Zwei-Faktor-Anmeldung einrichten, ausschalten, neue Codes | statisch |
| `/konto/abmelden` | Abmelden (POST) | Endpunkt |
| `/konto/passwort` | Passwort festlegen oder ändern | statisch |
| `/einrichtung` | Ersteinrichtung | statisch |
| `/konto` | Konto: API-Schlüssel, Modell, Kostenlimit, Passwort | interaktiv |
| `/verwaltung` | Konten verwalten | interaktiv |

- Gestaltung nach `docs/gestaltung-003.md` mit den Bausteinen aus `Components/Ui/`. Kopf: rechts die E-Mail-Adresse, «Konto», bei Administratoren «Verwaltung», «Abmelden».
- **Glossar (Ergänzung):** Konto, Anmelden, Abmelden, Ersteinrichtung, Verwaltung, Administrator, API-Schlüssel, Modell, Kostenlimit, Einmal-Passwort, gesperrt, Zwei-Faktor-Anmeldung, Authenticator-App, Code, Wiederherstellungscode. Die Sperrliste aus Spec 003 gilt für die neuen Seiten; «API» ist nicht gesperrt.
- Das Formular «Neues Briefing» zeigt unter «Weitere Angaben» die Auswahl «Modell» (AK-4.3). Die Startbereitschaft nennt in `accounts` Modell und «dein Schlüssel» (AK-5.2).

## 8. Modellvergleich (Task 0.1)

- `evals --suite smoke --mode recorded --variant workflow`, je einmal mit `WEIBEL_MODEL_RESEARCH/TRAVEL/AUTHOR/REVIEWER` = Haiku 5.5, Sonnet 5.5 und Opus 5.5, über das Abo (`claude-code`), Judge unverändert Opus 5.5.
- Vorher `--dry-run` je Modell; die geschätzten Kosten lege ich Sandro zur Bestätigung vor (Richtwert aus Spec 002: Sonnet etwa 1.70 USD inklusive Judge für die Smoke-Suite).
- Ergebnis: Erfolgsquote, Faktentreue, Kosten und Latenz pro Briefing je Modell in `evals/results/` und `docs/modellvergleich-004.md`. Besteht Haiku die Prüfungen nicht verlässlich, steht das im Text zur Modellwahl, und Sandro entscheidet, ob Haiku wählbar bleibt (Entscheidungsprotokoll).

- Umsetzung (Task 0.1): Drei Durchgänge der Smoke-Suite am 17.12.2026 (Haiku `20261217-144453`, Opus `20261217-145058`, Sonnet `20261217-145416`), alle 4 von 4 bestanden. Kosten pro vollem Briefing: Haiku etwa 0.04 USD, Sonnet 0.55 bis 0.86 USD, Opus 1.88 bis 2.37 USD; Latenz p50 87 s, 72 s, 149 s. Auswertung und Vorschlag für die Texte in `docs/modellvergleich-004.md`. Kosten des Vergleichs 6.73 USD Abo-Kontingent (geschätzt 5.15 USD). `report-smoke-recorded.md` bleibt unverändert; der neueste Lauf der Variante `workflow` ist Sonnet.

## 9. Sicherheit (AK-9.1)

Prüfliste, Auszug aus OWASP ASVS 5.0 Level 1:

| Bereich | Punkt | Nachweis |
|---|---|---|
| Passwörter | mindestens 12 Zeichen, keine Komplexitätsregeln, Hash mit Salt | Unit-Test der Optionen |
| Anmeldung | gleiche Meldung für unbekanntes Konto und falsches Passwort; Sperre nach 5 Fehlversuchen; Rate-Limit | Integrationstests |
| Sitzung | Cookie `HttpOnly`, `SameSite=Strict`; neue Sitzung nach Anmeldung; Abmelden beendet sie; Sperren beendet sie | Integrationstests |
| CSRF | Antiforgery auf jedem Formular-POST | Test ohne Token ergibt 400 |
| Zugriff | Fallback-Policy, 404 für fremde Briefings und für «Verwaltung» ohne Rolle | Tests mit zwei Konten |
| Weiterleitung | `returnUrl` nur lokal (`LocalRedirect`) | Test mit externer Adresse |
| Zwei Faktoren | TOTP mit der Toleranz von Identity (±2 Zeitschritte); Wiederherstellungscodes einmalig; Fehlversuche zählen zur Sperre | Integrationstests mit fester Uhr |
| Geheimnisse | API-Schlüssel und Authenticator-Schlüssel verschlüsselt; API-Schlüssel maskiert, nie in Logs, Traces und Dateien | Test mit Testschlüssel (AK-3.5) |
| Header | CSP und Sicherheits-Header aus Spec 002 auch auf den neuen Seiten | bestehender Test erweitert |

## 10. Tests

- **Unit:** Betriebsart, Einmal-Passwort, Inhalt des QR-Codes, Maskierung, Filter für Schlüssel, abgeleitete Konfiguration, Zuordnung der Fehler von Anthropic, `IApiKeyCheck` mit Fake-Handler.
- **Integration (`WebApplicationFactory`, SQLite in einem temporären Ordner):** Ersteinrichtung, Anmeldung, Zwei-Faktor-Anmeldung mit Code aus einem TOTP-Generator im Test und mit Wiederherstellungscode, Zurücksetzen durch Administratoren, Sperre, Rate-Limit, Abmelden, Rollen, Verwaltung, Schlüssel speichern und löschen, Briefing mit Fake-Chat-Client und zwei Konten (Trennung, Modell, Kostenlimit, Fortsetzen), Löschen eines Kontos.
- **bUnit:** Konto, Verwaltung, Startbereitschaft pro Person, Modellauswahl im Formular, Sperrliste.
- **Browser (Playwright, axe):** Ersteinrichtung, Anmelden, Schlüssel hinterlegen (Fake-Prüfung), Briefing, Abmelden; 1280 und 360 Pixel.
- Kein Test ruft Anthropic auf; `IApiKeyCheck` und der Chat-Client sind in allen Tests Fakes (AK-9.3).

## 11. Docker, CI und Konfiguration

- **Neue Variablen** in `.env.example`: `WEIBEL_WEB_AUTH` (`local` oder `accounts`), `WEIBEL_WEB_MAX_COST_USD_LIMIT` (5.00).
- **`docker-compose.yml`:** `weibel-web` mit `WEIBEL_WEB_AUTH: accounts`. Datenbank und Schlüsselring liegen im Volume `weibel-data`.
- **`Dockerfile`:** keine neue Stufe; die SQLite-Bibliothek kommt mit dem NuGet-Paket.
- **CI-Smoke-Test:** erwartet in `accounts` `/health` = `Healthy` (beide Server erreichbar, Sprachmodell pro Person), `/` leitet auf `/konto/anmelden` weiter, die Anmeldeseite lädt. Der bisherige Fall «Sprachmodell nicht bereit» bleibt als Test in `local` erhalten.
- **`.gitignore`/`.dockerignore`:** `data/` ist schon ausgeschlossen (Datenbank und Schlüsselring liegen dort).

## 12. Risiken

| Risiko | Gegenmassnahme |
|---|---|
| Schlüssel gelangt in Logs oder Traces | Schlüssel nur kurz im Speicher, Filter als zweite Sicherung, Test mit Testschlüssel |
| Verlust des Schlüsselrings macht Schlüssel unlesbar | Meldung «neu hinterlegen», Hinweis im README zur Sicherung des Volumes |
| Haiku besteht die Faktenprüfung schlechter | Modellvergleich vor der Umsetzung, ehrliche Texte zur Wahl, Entscheid durch Sandro |
| Opus überschreitet das Kostenlimit | Kostenlimit pro Person, Texte mit typischen Kosten |
| Blazor-Interaktivität und Identity-Cookies | Anmeldeseiten statisch gerendert, Vorlage der Doku für .NET 10 |
| Kosten bei der Entwicklung | Entwicklung in `local` mit Abo, Tests mit Fakes, echter Schlüssel nur durch Sandro |

## 13. Entscheidungsprotokoll

| Datum | Entscheid | Begründung |
|---|---|---|
| 2026-12-17 | Spec 004 umfasst Konten, eigenen API-Schlüssel und Modellwahl; Betrieb im Internet bleibt ausgeklammert (bestätigt von Sandro) | Wunsch Sandro; Internetbetrieb braucht TLS, Missbrauchsschutz und Datenschutz und ist eine eigene Spec |
| 2026-12-17 | Zwei-Faktor-Anmeldung mit Authenticator-App (TOTP) und Wiederherstellungscodes, freiwillig (Entscheid Sandro: «das einfachste») | in Identity eingebaut; schützt den kostenpflichtigen Schlüssel; SMS und E-Mail bräuchten externe Dienste |
| 2026-12-17 | QR-Code mit QRCoder als SVG auf dem Server | kein JavaScript nötig, CSP bleibt unverändert |
| 2026-12-17 | Lokale Konten mit ASP.NET Core Identity, EF Core und SQLite statt externer Anmeldung | im Framework enthalten, läuft offline und im Container, kein externer Dienst |
| 2026-12-17 | Konten legt ein Administrator an, keine Selbstregistrierung, kein E-Mail-Versand | jede Person bringt einen kostenpflichtigen Schlüssel mit; kein Mailserver nötig |
| 2026-12-17 | Ein Modell für alle Rollen, Haiku 5.5, Sonnet 5.5 oder Opus 5.5, Standard Sonnet 5.5 | Wunsch Sandro; einfache Wahl, Preise schon in `ModelPrices` |
| 2026-12-17 | Betriebsart `local` bleibt für die Entwicklung | LLM-Aufrufe in der Entwicklung nur über das Abo (`CLAUDE.md`) |
| 2026-12-17 | Kostenlimit pro Person im Konto | ein Briefing mit Opus kostet etwa doppelt so viel wie mit Sonnet und würde das Limit des Servers von 1.50 USD erreichen |
| 2026-12-17 | Modellvergleich als erster Task | die Texte zur Modellwahl brauchen Zahlen; ob Haiku taugt, entscheidet über die Auswahl |
| 2026-12-18 | Task 0.1, Entscheid Sandro: Haiku 5.5 bleibt wählbar, mit dem Text aus `docs/modellvergleich-004.md` | Haiku bestand im Modellvergleich alle Prüfungen, Faktentreue 0.97; der Text sagt offen, dass es weniger genau belegt |
| 2026-12-18 | Task 0.1, Entscheid Sandro: Opus 5.5 verlangt ein Kostenlimit von mindestens 3 USD; Task 1.2 schlägt 3 USD vor, sobald Opus gewählt wird, und speichert bzw. startet mit Opus nicht unter diesem Wert. Liegt `WEIBEL_WEB_MAX_COST_USD_LIMIT` unter 3 USD, ist Opus nicht wählbar, mit Hinweis | beide vollen Briefings mit Opus kosteten im Modellvergleich mehr als das Standardlimit von 1.50 USD (1.88 und 2.37 USD) |
| 2026-12-18 | Task 0.2: Fallback-Policy «angemeldet» und eine schlichte Seite `/konto/anmelden` («Die Anmeldung mit Konto folgt in Kürze.») schon in Task 0.2 statt 0.3; Task 0.3 ersetzt die Seite durch die Anmeldung | sonst wären im Container (immer `accounts`) bis Task 0.3 alle Briefings ohne Anmeldung sichtbar; der CI-Smoke-Test aus Abschnitt 11 braucht die Weiterleitung schon jetzt (Zustimmung Sandro) |
| 2026-12-18 | Task 0.2: `WEIBEL_WEB_MAX_COST_USD_LIMIT` kommt erst mit Task 1.2 in `.env.example` | dort wird die Variable gebraucht (Zustimmung Sandro) |
| 2026-12-18 | Task 0.3: Die Ersteinrichtung verlangt statt der Begrenzung auf `127.0.0.1` einen **Einrichtungscode**: Solange kein Konto existiert, erzeugt die Web-UI beim Start einen Code (12 Zeichen ohne verwechselbare Zeichen, `RandomNumberGenerator`) und schreibt ihn ins Log; nach der Ersteinrichtung verfällt er | im Container kommt jede Anfrage aus dem Docker-Netz, nicht von `127.0.0.1`; die Ersteinrichtung wäre dort nie möglich. Der Code gilt lokal und im Container gleich und schützt auch bei einem späteren Betrieb im Internet (Zustimmung Sandro) |
| 2026-12-18 | Task 0.3: Cookie immer `weibel-auth`, `Secure` wie die Anfrage; kein `__Host-weibel` | `__Host-` verlangt HTTPS, und HTTPS gehört zum Betrieb im Internet einer späteren Spec (Zustimmung Sandro) |
| 2026-12-18 | Task 0.3: «Verwaltung» im Kopf erst mit Task 0.4; «Konto» jetzt mit einer schlichten Seite (E-Mail-Adresse, «Passwort ändern») | sonst führte der Link bis Task 0.4 auf 404 (Zustimmung Sandro) |
| 2026-12-18 | Task 0.3: «Passwort festlegen» nach einem Einmal-Passwort ohne erneute Eingabe des Einmal-Passworts; «Passwort ändern» verlangt das bisherige Passwort (AK-1.5) | die Person hat sich eben mit dem Einmal-Passwort angemeldet (Zustimmung Sandro) |
| 2026-12-18 | Task 0.3: Rate-Limit (10 POST pro Minute und Adresse) auch auf der Ersteinrichtung | sie nimmt den Einrichtungscode entgegen |
| 2026-12-18 | Task 0.3: Abmelden erneuert den Security-Stamp; damit enden alle Sitzungen der Person, auch auf anderen Geräten | eine kopierte Sitzung ist sonst bis zum Ablauf gültig (AK-1.3: Abmelden beendet die Sitzung auf dem Server) |
| 2026-12-18 | Task 0.4: Sperren und Löschen betreffen in 0.4 nur Konto und Schlüssel; laufende Briefings beim Sperren abbrechen kommt mit Task 1.3, ihre Briefings beim Löschen mitlöschen mit Task 1.4 | wem ein Briefing gehört, steht erst ab Task 1.3 in `run.json` (`owner`); bis dahin gehören Briefings niemandem (Zustimmung Sandro) |
| 2026-12-18 | Task 0.4: In der Verwaltung lässt sich das eigene Konto nicht sperren, löschen oder zum Benutzer machen; auch kein Einmal-Passwort dafür (es würde die eigene Sitzung beenden) | sonst sperrt man sich aus Versehen selbst aus; das eigene Konto ändert man unter «Konto» (Zustimmung Sandro) |
| 2026-12-18 | Task 0.4: Sperren ohne Rückfrage, Löschen mit Rückfrage (AK-2.5) | Sperren lässt sich rückgängig machen (Zustimmung Sandro) |
| 2026-12-18 | Task 0.4: Der Kopf prüft in der interaktiven Verbindung den Security-Stamp bei jedem Seitenwechsel, zusätzlich zur Revalidierung alle 5 Minuten | AK-2.3: Sitzungen eines gesperrten Kontos enden spätestens beim nächsten Seitenaufruf, auch ohne neue HTTP-Anfrage |
| 2026-12-18 | Task 0.5: `/konto/zwei-faktor` statisch mit Formular-POST statt interaktiv | Einschalten, Ausschalten und neue Schlüssel ändern den Security-Stamp; das Cookie muss in derselben HTTP-Antwort erneuert werden (`RefreshSignInAsync`), sonst wäre die Person abgemeldet (Zustimmung Sandro) |
| 2026-12-18 | Task 0.5: Toleranz der Codes wie in Identity, ±2 Zeitschritte (etwa ±60 Sekunden), statt einem Zeitschritt | ein Zeitschritt bräuchte einen eigenen TOTP-Anbieter; der Plan verlangt keinen eigenen Code für TOTP (Zustimmung Sandro) |
| 2026-12-18 | Task 0.5: Verschlüsselung von Authenticator-Schlüssel und Wiederherstellungscodes in einem eigenen `UserStore` (`ProtectedUserStore`, Data Protection) statt `ProtectPersonalData` | `ProtectPersonalData` verschlüsselt auch E-Mail-Adresse und Benutzername, verlangt eine deterministische Verschlüsselung für die Suche und eine Migration; Identity legt auch die Wiederherstellungscodes sonst im Klartext ab (Zustimmung Sandro) |
| 2026-12-18 | Task 0.5: Ausschalten und neue Wiederherstellungscodes gehen mit einem Code aus der App oder einem Wiederherstellungscode (der dabei verbraucht wird) | auch ohne Telefon lässt sie sich ausschalten (Zustimmung Sandro) |
| 2026-12-18 | Task 0.5: Zurücksetzen in der Verwaltung ohne Rückfrage | die Person kann sie danach wieder einrichten, wie beim Sperren (Zustimmung Sandro) |
| 2026-12-18 | Task 1.1: Logs der Web-UI nur über die Konsole, mit Filter für API-Schlüssel (`RedactingConsoleFormatter`); die übrigen Standard-Logger (Debug, EventSource) entfallen | Weibel nutzt sie nicht; so läuft jede Logzeile durch den Filter (Zustimmung Sandro) |
| 2026-12-18 | Task 1.1: Löschen des API-Schlüssels mit Rückfrage | danach lässt sich kein Briefing mehr starten (Zustimmung Sandro) |
| 2026-12-18 | Task 1.1: Ein Rate-Limit (429) bei der Prüfung gilt als «nicht erreichbar, später erneut versuchen» | der Schlüssel ist dabei nicht als ungültig erkannt; nichts wird gespeichert (Zustimmung Sandro) |
| 2026-12-18 | Task 1.2: Ohne gespeicherten Wert gilt das Kostenlimit des Servers (höchstens die Obergrenze); erst «Speichern» hält einen eigenen Wert fest | ändert der Server sein Limit, folgt das Konto, solange die Person nichts eingestellt hat (Zustimmung Sandro) |
| 2026-12-18 | Task 1.2: Opus im Formular mit einem Kostenlimit unter 3 USD im Konto startet nicht; die Meldung verweist auf «Konto», das Formular hat kein eigenes Feld für das Kostenlimit | die Spec sieht das Kostenlimit nur im Konto vor (Zustimmung Sandro) |
| 2026-12-18 | Task 1.2: Im Konto Auswahlkarten mit den drei Sätzen, im Formular eine Auswahlliste mit dem Satz des gewählten Modells als Hinweis | «Weitere Angaben» bleibt kurz (Zustimmung Sandro) |
| 2026-12-18 | Task 1.2: Das Modell aus dem Formular geht erst mit Task 1.3 an den `RunCoordinator` | erst dort entsteht die abgeleitete Konfiguration mit Schlüssel, Modell und Kostenlimit; ein Parameter ohne Wirkung wäre irreführend |
| 2026-12-18 | Task 1.3: Die Fehler von Anthropic ordnet `LlmFailures` in Weibel.Core zu, der Runner speichert die Kategorie als `llm_failure` in `run.json` (statt der Zuordnung im `RunCoordinator`) | der Coordinator sieht nur das Ergebnis, nicht die Ausnahme; so stimmt die Meldung auch nach einem Neustart (Zustimmung Sandro) |
| 2026-12-18 | Task 1.3: Andere 5xx-Fehler als 529 erhalten denselben Text wie «überlastet»: «Anthropic ist gerade überlastet oder gestört.» | für die Person ist der nächste Schritt derselbe (Zustimmung Sandro) |
| 2026-12-18 | Task 1.3: Briefings ohne `owner` lassen sich in `accounts` in der Web-UI nicht fortsetzen; die Meldung verweist auf `weibel resume` | ihnen ist kein Schlüssel zugeordnet; ab Task 1.4 erscheinen sie nicht mehr in den Listen (Zustimmung Sandro) |
| 2026-12-18 | Task 1.3: Beim Fortsetzen gilt das aktuelle Kostenlimit des Kontos, das Mindestlimit für Opus wird nicht erneut geprüft | das Briefing ist mit gültigen Werten gestartet; ein später gesenktes Limit soll es nicht blockieren, sondern begrenzen |
| 2026-12-18 | Task 1.4: Ein fremdes oder unbekanntes Briefing zeigt die Seite «Briefing nicht gefunden» aus Spec 003 mit HTTP 404; weil Blazor den Inhalt einer 404-Antwort den Statuscode-Seiten überlässt, zeigt `/not-found` diesen Text für Adressen `/runs/<id>` | derselbe Text wie bisher, dieselbe Antwort für fremd und unbekannt (AK-6.2), Zustimmung Sandro |
| 2026-12-18 | Task 1.4: Ein Briefing, das beim Löschen eines Kontos ein anderer Prozess hält (z. B. `weibel resume`), bleibt im Datenordner; die Verwaltung meldet die Zahl, das Konto wird trotzdem gelöscht | ohne Besitzer sieht es niemand mehr (AK-6.3), Zustimmung Sandro |
| 2026-12-18 | Task 2.1: Das Rate-Limit (10 Versuche pro Minute und Adresse) gilt auch für POST auf «Passwort ändern» und «Zwei-Faktor» | Identity zählt Fehlversuche beim Passwortwechsel nicht; mit einer übernommenen Sitzung liess sich das bisherige Passwort sonst unbegrenzt raten (Zustimmung Sandro) |
| 2026-12-18 | Task 2.1: Der unverschlüsselte Schlüsselring im Datenordner wird begründet, nicht behoben; Verschlüsselung mit Zertifikat unter «Offene Fragen» | unter Linux kein DPAPI; an `127.0.0.1` ist der Datenordner die Vertrauensgrenze, wie für `weibel.db` (Zustimmung Sandro) |
| 2026-12-18 | Task 2.1: Die Toleranz der Codes wird mit der echten Uhr geprüft statt mit einer festen | Identity rechnet mit der echten Uhr; der Test rechnet relativ zu ihr und wartet vor einem Wechsel des Zeitschritts (Zustimmung Sandro) |
| 2026-12-18 | Task 2.2: `<main>` trägt `data-interaktiv="ja"`, sobald die Seite interaktiv ist | Konto und Verwaltung sind interaktiv; der Browser-Durchgang wartet darauf, statt mit fester Wartezeit zu klicken |
| 2026-12-18 | Task 2.2: Die Tastaturprüfung zählt eine Gruppe von Optionsfeldern als einen Halt | So verhält sich Tab im Browser (Pfeiltasten wechseln innerhalb der Gruppe); vorher meldete die Prüfung die nicht gewählten Modelle als unerreichbar |
| 2026-12-18 | Task 3.1: Kein GIF eines echten Briefings mit Konto, nur Bilder aus dem Browser-Durchgang | Ein echtes Briefing mit eigenem Schlüssel kostet API-Guthaben, und Claude sieht nie einen echten Schlüssel; die Bilder zeigen die neuen Seiten (Zustimmung Sandro) |
