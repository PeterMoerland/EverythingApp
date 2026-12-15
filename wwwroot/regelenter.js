// Enter in een invoertabel gaat naar dezelfde kolom op de volgende regel, zoals in Excel (punt van Leon, 15-12-2026,
// voor de regels van een bestelling). Shift+Enter gaat een regel omhoog. Geldt voor elke <table data-enter-omlaag>.
// Het veld wordt eerst verlaten (dan bewaart Blazor de waarde en tekent hij zo nodig een nieuwe lege regel); daarna
// krijgt het veld eronder de focus, met de inhoud geselecteerd. Opent het bewaren een venster (bijvoorbeeld de keuze
// uit meer artikelen met dezelfde code), dan blijft de focus daar. Alt+Enter en Ctrl+Enter blijven wat ze waren.
(function () {
    document.addEventListener('keydown', e => {
        if (e.key !== 'Enter' || e.altKey || e.ctrlKey || e.metaKey || e.isComposing) return;
        const veld = e.target;
        if (!(veld instanceof HTMLInputElement) || veld.type === 'checkbox' || veld.type === 'button') return;
        const tabel = veld.closest('table[data-enter-omlaag]');
        const cel = veld.closest('td'), rij = veld.closest('tr');
        if (!tabel || !cel || !rij || !rij.parentElement || rij.parentElement.tagName !== 'TBODY') return;
        e.preventDefault();
        const body = rij.parentElement;
        const doel = [...body.rows].indexOf(rij) + (e.shiftKey ? -1 : 1), kolom = cel.cellIndex;
        const nr = [...cel.querySelectorAll('input')].filter(i => i.type !== 'hidden').indexOf(veld);
        veld.blur();                                        // verlaat het veld: de waarde wordt bewaard
        if (doel < 0) { veld.focus(); return; }
        let pogingen = 0;
        (function zoek() {
            if (document.querySelector('.cmdk-overlay')) return;            // er is een venster opengegaan: daar verder
            const r = tabel.isConnected ? tabel.tBodies[0] && tabel.tBodies[0].rows[doel] : null;
            const velden = r && r.cells[kolom] ? [...r.cells[kolom].querySelectorAll('input')].filter(i => i.type !== 'hidden' && !i.disabled) : [];
            const naar = velden[Math.max(0, Math.min(nr, velden.length - 1))];
            // even wachten: de nieuwe lege regel onderaan staat er pas na het bewaren
            if (!naar || pogingen < 2) { if (++pogingen < 40) setTimeout(zoek, 60); return; }
            naar.focus();
            try { naar.select(); } catch (x) { }
        })();
    }, true);
})();
