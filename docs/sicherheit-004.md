# Sicherheitsprüfung Spec 004

Nachweis zu AK-9.1: die Prüfliste aus `specs/004-konten/plan.md`, Abschnitt 9 (Auszug aus OWASP ASVS 5.0, Level 1, für Anmeldung, Sitzung, Zugriff und gespeicherte Geheimnisse). Jeder Punkt hat Tests (Klasse und Methode in `tests/Weibel.Web.Tests/`) oder eine Begründung. Ein Architekturtest prüft, dass jeder genannte Test existiert und jeder Bereich der Prüfliste hier vorkommt.

Stand: Task 2.1, 2026-12-18. Alle Tests laufen gegen SQLite und Fakes, ohne Kosten (AK-9.3).

## Prüfliste

| Bereich | Punkt | Nachweis |
|---|---|---|
| Passwörter | mindestens 12 Zeichen, keine Komplexitätsregeln, Hash mit Salt | `SecurityTests.Passwords_need_twelve_characters_without_rules_of_complexity_and_are_stored_with_salt`, `SignInTests.The_setup_without_the_code_or_a_good_password_creates_no_account` |
| Anmeldung | gleiche Meldung für unbekanntes Konto und falsches Passwort | `SignInTests.An_unknown_account_and_a_wrong_password_get_the_same_message` |
| Anmeldung | Sperre nach 5 Fehlversuchen | `SignInTests.Five_failed_attempts_lock_the_account_for_15_minutes`, `TwoFactorTests.Five_wrong_codes_lock_the_account` |
| Anmeldung | Rate-Limit | `SignInTests.More_than_ten_attempts_a_minute_get_429`, `SecurityTests.Guessing_the_current_password_or_a_code_with_a_session_is_limited_too` |
| Sitzung | Cookie `HttpOnly`, `SameSite=Strict` | `SignInTests.The_session_cookie_is_http_only_same_site_strict_and_ends_with_the_browser` |
| Sitzung | neue Sitzung nach Anmeldung | `SecurityTests.Every_sign_in_starts_a_new_session_and_a_planted_cookie_never_becomes_one` |
| Sitzung | Abmelden beendet sie | `SignInTests.Sign_out_ends_the_session_on_the_server_also_for_a_copy_of_the_cookie`, `SignInTests.Changing_the_password_needs_the_current_one_and_ends_other_sessions` |
| Sitzung | Sperren beendet sie | `AccountAdminTests.A_locked_account_cannot_sign_in_and_its_session_ends_at_the_next_page`, `AccountAdminTests.A_new_one_time_password_replaces_the_old_password_and_ends_sessions` |
| CSRF | Antiforgery auf jedem Formular-POST | `SignInTests.Forms_without_the_antiforgery_token_get_400`, `SecurityTests.Every_form_of_the_accounts_without_the_antiforgery_token_gets_400` |
| Zugriff | Fallback-Policy | `AccountsHostTests.Without_sign_in_every_page_and_download_leads_to_the_sign_in`, `SignInTests.Without_an_account_every_page_leads_to_the_setup_with_a_code_from_the_log` |
| Zugriff | 404 für fremde Briefings | `OwnBriefingsTests.A_foreign_briefing_answers_like_an_unknown_one_also_for_administrators`, `OwnBriefingsTests.Only_files_of_own_briefings_can_be_downloaded`, `OwnBriefingsTests.A_foreign_briefing_cannot_be_decided`, `PersonalRunTests.A_foreign_briefing_cannot_be_cancelled` |
| Zugriff | 404 für «Verwaltung» ohne Rolle | `AdministrationPageTests.Only_administrators_reach_the_administration_others_get_404`, `AccountAdminTests.A_person_who_lost_the_role_can_no_longer_act_even_with_an_old_principal` |
| Weiterleitung | `returnUrl` nur lokal | `SignInTests.The_sign_in_never_leads_to_another_site`, `SignInTests.Only_local_addresses_count_as_way_back` |
| Zwei Faktoren | TOTP mit der Toleranz von Identity (±2 Zeitschritte) | `SecurityTests.Codes_of_the_app_count_within_two_time_steps_and_not_beyond` |
| Zwei Faktoren | Wiederherstellungscodes einmalig | `TwoFactorTests.A_recovery_code_signs_in_once`, `TwoFactorTests.New_recovery_codes_need_a_valid_code_and_replace_the_old_ones` |
| Zwei Faktoren | Fehlversuche zählen zur Sperre | `TwoFactorTests.Five_wrong_codes_lock_the_account` |
| Geheimnisse | API-Schlüssel und Authenticator-Schlüssel verschlüsselt | `ApiKeyTests.A_valid_key_is_stored_encrypted_with_hint_and_date`, `TwoFactorTests.Key_and_recovery_codes_are_not_stored_as_plain_text` |
| Geheimnisse | API-Schlüssel maskiert, nie in Logs, Traces und Dateien | `ApiKeyTests.The_card_saves_a_key_shows_it_masked_and_clears_the_field`, `ApiKeyTests.The_key_appears_nowhere_in_plain_text_not_in_files_pages_spans_or_markup`, `ApiKeyTests.The_console_log_filters_keys_in_messages_and_exceptions`, `ApiKeyTests.Saving_deleting_and_a_rejected_key_are_spans_without_the_key`, `PersonalRunTests.A_briefing_runs_with_the_model_of_the_person_and_never_writes_the_key`, `PersonalRunTests.A_key_refused_by_anthropic_ends_the_briefing_with_the_category_and_without_the_key` |
| Header | CSP und Sicherheits-Header aus Spec 002 auch auf den neuen Seiten | `WebHostTests.Every_page_sends_the_security_headers_and_has_no_inline_script`, `SecurityTests.The_pages_of_the_accounts_send_the_security_headers` |

## Begründungen

- **TOTP ohne feste Uhr:** Identity prüft die Codes gegen die echte Uhr; eine feste Uhr lässt sich nicht einsetzen. Der Test berechnet die Codes darum relativ zur echten Zeit, ±2 Zeitschritte werden angenommen, ±3 abgelehnt, und er wartet, wenn ein Zeitschritt in weniger als 3 Sekunden endet.
- **Antiforgery auf den interaktiven Seiten:** «Konto» (Schlüssel, Modell) und «Verwaltung» schicken keine Formulare, sondern arbeiten über die Verbindung von Blazor (WebSocket). Der Browser sendet das Cookie mit `SameSite=Strict` bei einer fremden Seite nicht mit; ohne Cookie entsteht keine angemeldete Verbindung. Jede Aktion prüft zudem Person und Rolle in der Datenbank.
- **Cookie `Secure` wie die Anfrage:** Die Web-UI läuft nur an `127.0.0.1` und ohne HTTPS; `Secure` setzt sie, sobald die Anfrage HTTPS ist (Entscheid Task 0.3). Erzwungenes HTTPS gehört zum Internetbetrieb einer späteren Spec.

## Befunde

1. **Behoben: «Passwort ändern» und «Zwei-Faktor» ohne Grenze für Versuche.** Wer eine fremde Sitzung übernimmt, konnte das bisherige Passwort bzw. einen Code unbegrenzt raten; Identity zählt Fehlversuche bei «Passwort ändern» nicht. Das Rate-Limit (10 Versuche pro Minute und Adresse) gilt jetzt auch für POST auf `/konto/passwort` und `/konto/zwei-faktor`. Test: `SecurityTests.Guessing_the_current_password_or_a_code_with_a_session_is_limited_too`.
2. **Begründet: Schlüsselring unverschlüsselt im Datenordner.** Die Data Protection meldet beim Start «No XML encryptor configured»: Die Schlüssel in `keys/` liegen im Klartext, und wer den Datenordner lesen kann, kann damit API-Schlüssel und Authenticator-Schlüssel entschlüsseln. Unter Linux gibt es kein DPAPI; nötig wäre ein Zertifikat, das ausserhalb des Datenordners liegt. Für den Betrieb an `127.0.0.1` ist der Datenordner die Vertrauensgrenze, wie für `weibel.db`; die Sicherung beschreibt die README (Task 3.1). Die Verschlüsselung mit Zertifikat steht unter «Offene Fragen» in `specs/004-konten/spec.md`, für den Internetbetrieb.
