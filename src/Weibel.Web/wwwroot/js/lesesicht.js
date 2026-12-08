// Reading view of a briefing (spec 003, AK-2.5). The sections are <details>, so opening and closing works without
// this script, also with the keyboard. The script adds two things: «Alle aufklappen» / «Alle zuklappen», and a
// reference [n] leads to its source: it opens the section with the sources, scrolls there and puts the focus on the
// source. The page keeps its address: with <base href="/"> the browser would resolve «#quelle-1» against the root and
// leave the page. A question in a dialog is scrolled to the middle of the window when it gets the focus. Listeners on the document, so it works after the enhanced navigation of Blazor too; the click is taken
// while capturing, before Blazor sees the link. No inline script: the Content-Security-Policy allows only 'self'.
(() => {
    'use strict';

    const sectionsOf = (reader) => Array.from(reader.querySelectorAll('details[data-abschnitt]'));

    const update = (reader) => {
        const button = reader.querySelector('[data-alle-abschnitte]');
        if (!button) {
            return;
        }

        const allOpen = sectionsOf(reader).every((section) => section.open);
        button.textContent = allOpen ? 'Alle zuklappen' : 'Alle aufklappen';
        button.setAttribute('aria-expanded', allOpen ? 'true' : 'false');
    };

    document.addEventListener('click', (event) => {
        const target = event.target instanceof Element ? event.target : null;
        const all = target?.closest('[data-alle-abschnitte]');
        if (all) {
            const reader = all.closest('[data-lesesicht]');
            const sections = sectionsOf(reader);
            const open = sections.some((section) => !section.open);
            sections.forEach((section) => { section.open = open; });
            update(reader);
            return;
        }

        const reference = target?.closest('[data-lesesicht] a.quellenverweis');
        const source = reference ? document.getElementById(reference.getAttribute('href').slice(1)) : null;
        if (!source) {
            return;
        }

        event.preventDefault();
        event.stopPropagation();
        const section = source.closest('details[data-abschnitt]');
        if (section && !section.open) {
            section.open = true;
        }

        source.setAttribute('tabindex', '-1');
        source.scrollIntoView({ block: 'center' });
        source.focus({ preventScroll: true });
    }, true);

    // A question before approving, rejecting or cancelling gets the focus; on a small screen the browser scrolls only
    // as far as needed and the question stays half hidden. Put it in the middle of the window.
    document.addEventListener('focusin', (event) => {
        const question = event.target instanceof Element ? event.target.closest('[role=alertdialog]') : null;
        if (question) {
            requestAnimationFrame(() => question.scrollIntoView({ block: 'center' }));
        }
    });

    // toggle does not bubble: listen while capturing.
    document.addEventListener('toggle', (event) => {
        const reader = event.target instanceof Element ? event.target.closest('[data-lesesicht]') : null;
        if (reader) {
            update(reader);
        }
    }, true);
})();
