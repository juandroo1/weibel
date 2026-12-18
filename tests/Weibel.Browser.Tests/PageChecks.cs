using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;

using Microsoft.Playwright;

namespace Weibel.Browser.Tests;

/// <summary>Checks on every page of the walk: axe (AK-7.2), no scrolling sideways (AK-7.3), keyboard focus (AK-7.2).</summary>
internal static class PageChecks
{
    private static readonly AxeRunOptions WcagAa = new()
    {
        RunOnly = new RunOnlyOptions { Type = "tag", Values = ["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"] },
    };

    /// <summary>No violation of impact «serious» or «critical»; the message names rule, element and help.</summary>
    public static async Task NoSeriousViolationsAsync(IPage page, string state)
    {
        // When the circuit starts, HeadOutlet renders the head anew and the <title> is briefly missing; axe must not
        // run in that moment (flaky «document-title» in the CI).
        await page.WaitForFunctionAsync("() => document.querySelector('head > title')?.textContent.trim().length > 0");
        var result = await page.RunAxe(WcagAa);
        var serious = result.Violations.Where(violation => violation.Impact is "serious" or "critical").ToList();
        Assert.True(
            serious.Count == 0,
            $"axe, {state}: " + string.Join(
                Environment.NewLine,
                serious.SelectMany(violation => violation.Nodes.Select(node => $"{violation.Id} ({violation.Impact}): {violation.Help} – {node.Html}"))));
    }

    /// <summary>
    /// The first Tab from the top of the page. After a navigation Blazor puts the focus on the heading
    /// (<c>FocusOnNavigate</c>), so a marker at the start of the page takes it first, as after loading a page in a tab.
    /// </summary>
    public static async Task TabFromTopAsync(IPage page)
    {
        await page.EvaluateAsync(
            """
            () => {
              const marker = document.createElement('span');
              marker.id = 'e2e-start';
              marker.tabIndex = -1;
              document.body.prepend(marker);
              window.scrollTo(0, 0);
              marker.focus();
            }
            """);
        await page.Keyboard.PressAsync("Tab");
        await page.EvaluateAsync("() => document.getElementById('e2e-start')?.remove()");
    }

    public static async Task NoScrollingSidewaysAsync(IPage page, string state)
    {
        // On a phone the browser zooms out to a page that is too wide, so the window grows with it; the screen does not.
        var widths = await page.EvaluateAsync<int[]>("() => [document.documentElement.scrollWidth, Math.min(window.innerWidth, screen.width)]");
        Assert.True(widths[0] <= widths[1], $"{state}: Seite {widths[0]} Pixel breit, Bildschirm {widths[1]} Pixel.");
    }

    public static async Task CheckAsync(IPage page, string state)
    {
        await NoSeriousViolationsAsync(page, state);
        await NoScrollingSidewaysAsync(page, state);
    }

    /// <summary>
    /// Tab from the top reaches every visible focusable element of the page, and each shows a focus outline
    /// (<c>:focus-visible</c>).
    /// </summary>
    public static async Task KeyboardReachesEverythingAsync(IPage page, string state)
    {
        var expected = await page.EvaluateAsync<string[]>(
            """
            () => [...document.querySelectorAll('a[href], button, input, select, textarea, summary, [tabindex]')]
              .filter(e => !e.disabled && e.tabIndex >= 0 && e.checkVisibility({ visibilityProperty: true })
                && !e.closest('details:not([open]) > :not(summary)'))
              // A group of radio buttons is one stop of Tab (the checked one, else the first); arrows move inside it.
              .filter((e, _, all) => {
                if (e.type !== 'radio' || !e.name) return true;
                const group = all.filter(o => o.type === 'radio' && o.name === e.name && o.form === e.form);
                return e === (group.find(o => o.checked) ?? group[0]);
              })
              .map((e, i) => { e.dataset.e2e = i; return `${i}: ${e.outerHTML.slice(0, 80)}`; })
            """);
        var reached = new List<string>();
        string? previous = null;
        for (var i = 0; i < 4 * expected.Length + 10; i++)
        {
            if (i == 0)
            {
                await TabFromTopAsync(page);
            }
            else
            {
                await page.Keyboard.PressAsync("Tab");
            }

            var focused = await page.EvaluateAsync<string[]?>(
                """
                () => {
                  const e = document.activeElement;
                  if (!e || e === document.body) return null;
                  const style = getComputedStyle(e);
                  // Marked by the list above: equal beginnings of markup (e.g. the sections) stay apart.
                  return [`${e.dataset.e2e ?? '?'}: ${e.outerHTML.slice(0, 80)}`, style.outlineStyle, style.outlineWidth];
                }
                """);
            // A date or time field takes several presses of Tab (day, month, year); the end is the page or the first again.
            if (focused is null || (focused[0] != previous && reached.Contains(focused[0])))
            {
                break;
            }

            previous = focused[0];
            if (reached.Contains(focused[0]))
            {
                continue;
            }

            Assert.True(focused[1] != "none" && focused[2] != "0px", $"{state}: kein sichtbarer Fokusrahmen bei {focused[0]}");
            reached.Add(focused[0]);
        }

        var missed = expected.Except(reached).ToList();
        Assert.True(missed.Count == 0, $"{state}: mit Tab nicht erreicht: {string.Join(" | ", missed)}; erreicht: {string.Join(" | ", reached)}");
    }
}
