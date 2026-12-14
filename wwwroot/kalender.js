// De kalender van de app voor alle datumvelden (wens Peter 14-12-2026, na het punt van Marc de Kock): een eigen pop-up
// met een kolom weeknummers, in plaats van de kalender van de browser (die geen weeknummers kan tonen).
//  - mdeKalender.open(anker, "jjjj-mm-dd", iso => ...) : gebruikt door NlDatum (het knopje naast het veld).
//  - Gewone <input type="date">: het kalenderteken van de browser is weg (app.css); een klik op het teken rechts in het
//    veld, of F4 / Alt+pijl-omlaag, opent deze kalender. Typen in het veld blijft zoals het was. De gekozen dag komt in
//    het veld met een input- en change-gebeurtenis, zodat Blazor hem ziet. min en max van het veld worden gevolgd.
//  - Klik op een weeknummer kiest de maandag van die week. Pijltjes lopen door de dagen, PageUp/PageDown door de maanden,
//    Enter kiest, Esc sluit. Sluit ook bij een klik ernaast, schuiven of een ander venster.
// Een veld met data-geen-kalender (op het veld of erboven) houdt de kalender van de browser niet en krijgt deze ook niet.
(function () {
    const MAANDEN = ['januari', 'februari', 'maart', 'april', 'mei', 'juni', 'juli', 'augustus', 'september', 'oktober', 'november', 'december'];
    const DAGEN = ['ma', 'di', 'wo', 'do', 'vr', 'za', 'zo'];
    let pop = null, staat = null;

    const iso = d => d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0');
    function lees(s) {
        const m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(s || '');
        if (!m) return null;
        const d = new Date(+m[1], +m[2] - 1, +m[3]);
        return d.getMonth() === +m[2] - 1 ? d : null;
    }
    const dag = (d, n) => new Date(d.getFullYear(), d.getMonth(), d.getDate() + n);
    function week(d) {                                    // ISO-weeknummer: de week van de donderdag
        const t = new Date(Date.UTC(d.getFullYear(), d.getMonth(), d.getDate()));
        const nr = (t.getUTCDay() + 6) % 7;
        t.setUTCDate(t.getUTCDate() - nr + 3);
        const eerste = new Date(Date.UTC(t.getUTCFullYear(), 0, 4));
        return 1 + Math.round(((t - eerste) / 86400000 - 3 + ((eerste.getUTCDay() + 6) % 7)) / 7);
    }

    function sluit(focusTerug) {
        if (!pop) return;
        const anker = staat && staat.anker;
        pop.remove(); pop = null; staat = null;
        document.removeEventListener('mousedown', buiten, true);
        window.removeEventListener('scroll', schuift, true);
        window.removeEventListener('resize', weg);
        window.removeEventListener('blur', weg);
        if (focusTerug && anker && anker.focus) try { anker.focus({ preventScroll: true }); } catch (e) { }
    }
    const weg = () => sluit(false);
    function buiten(e) { if (pop && !pop.contains(e.target) && e.target !== staat.anker) sluit(false); }
    function schuift(e) { if (pop && !pop.contains(e.target)) sluit(false); }

    function mag(d) { return !(staat.min && d < staat.min) && !(staat.max && d > staat.max); }

    function kies(d) {
        if (!mag(d)) return;
        const klaar = staat.klaar;
        sluit(true);
        klaar(iso(d));
    }

    function teken() {
        const s = staat, vandaag = new Date(); vandaag.setHours(0, 0, 0, 0);
        const eerste = new Date(s.focus.getFullYear(), s.focus.getMonth(), 1);
        const begin = dag(eerste, -((eerste.getDay() + 6) % 7));        // de maandag van de eerste week
        let h = '<div class="mk-kop"><button type="button" class="mk-nav" data-m="-1" title="Vorige maand (PageUp)" aria-label="Vorige maand">‹</button>'
              + '<span class="mk-maand">' + MAANDEN[eerste.getMonth()] + ' ' + eerste.getFullYear() + '</span>'
              + '<button type="button" class="mk-nav" data-m="1" title="Volgende maand (PageDown)" aria-label="Volgende maand">›</button></div>'
              + '<table class="mk-tabel" role="grid"><thead><tr><th class="mk-wk" title="Weeknummer">wk</th>'
              + DAGEN.map(d => '<th>' + d + '</th>').join('') + '</tr></thead><tbody>';
        for (let r = 0; r < 6; r++) {
            const ma = dag(begin, r * 7);
            h += '<tr><td class="mk-wk"><button type="button" tabindex="-1" data-d="' + iso(ma) + '"' + (mag(ma) ? '' : ' disabled')
               + ' title="Week ' + week(ma) + ': kies de maandag">' + week(ma) + '</button></td>';
            for (let k = 0; k < 7; k++) {
                const d = dag(ma, k), i = iso(d);
                const kl = (d.getMonth() !== eerste.getMonth() ? ' mk-buiten' : '') + (k > 4 ? ' mk-we' : '')
                         + (+d === +vandaag ? ' mk-nu' : '') + (s.gekozen && +d === +s.gekozen ? ' mk-gekozen' : '');
                h += '<td><button type="button" class="mk-dag' + kl + '" data-d="' + i + '" tabindex="' + (+d === +s.focus ? '0' : '-1') + '"'
                   + (mag(d) ? '' : ' disabled') + '>' + d.getDate() + '</button></td>';
            }
            h += '</tr>';
        }
        h += '</tbody></table><div class="mk-voet"><button type="button" class="mk-vandaag" data-d="' + iso(vandaag) + '"' + (mag(vandaag) ? '' : ' disabled')
           + '>Vandaag</button><span class="mk-weeknu">week ' + week(s.focus) + '</span>'
           + (s.leeg ? '<button type="button" class="mk-leeg" data-leeg="1">Leegmaken</button>' : '') + '</div>';
        pop.innerHTML = h;
        const f = pop.querySelector('.mk-dag[tabindex="0"]');
        if (f) f.focus({ preventScroll: true });
    }

    function plaats() {
        const a = staat.anker.getBoundingClientRect(), b = pop.offsetWidth, hg = pop.offsetHeight;
        let x = Math.min(Math.max(6, a.left), window.innerWidth - b - 6);
        let y = a.bottom + 4;
        if (y + hg > window.innerHeight - 6) y = a.top - hg - 4 >= 6 ? a.top - hg - 4 : Math.max(6, window.innerHeight - hg - 6);
        pop.style.left = x + 'px'; pop.style.top = y + 'px';
    }

    function open(anker, waarde, klaar, opties) {
        sluit(false);
        opties = opties || {};
        const gekozen = lees(waarde);
        const nu = new Date(); nu.setHours(0, 0, 0, 0);
        staat = { anker, klaar, gekozen, focus: gekozen || nu, min: lees(opties.min), max: lees(opties.max), leeg: opties.leeg !== false && !!gekozen };
        if (staat.min && staat.focus < staat.min) staat.focus = staat.min;
        if (staat.max && staat.focus > staat.max) staat.focus = staat.max;
        pop = document.createElement('div');
        pop.className = 'mde-kalender';
        pop.setAttribute('role', 'dialog');
        pop.setAttribute('aria-label', 'Datum kiezen');
        document.body.appendChild(pop);
        pop.addEventListener('click', e => {
            const k = e.target.closest('button');
            if (!k || k.disabled) return;
            if (k.dataset.m) { staat.focus = new Date(staat.focus.getFullYear(), staat.focus.getMonth() + (+k.dataset.m), 1); teken(); plaats(); }
            else if (k.dataset.leeg) { const kl = staat.klaar; sluit(true); kl(''); }
            else if (k.dataset.d) kies(lees(k.dataset.d));
        });
        pop.addEventListener('keydown', e => {
            const stap = { ArrowLeft: -1, ArrowRight: 1, ArrowUp: -7, ArrowDown: 7 }[e.key];
            if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); sluit(true); return; }
            if (e.key === 'Tab') { sluit(true); return; }
            if (stap) staat.focus = dag(staat.focus, stap);
            else if (e.key === 'PageUp' || e.key === 'PageDown') {
                const m = e.key === 'PageUp' ? -1 : 1, f = staat.focus;
                const laatste = new Date(f.getFullYear(), f.getMonth() + m + 1, 0).getDate();
                staat.focus = new Date(f.getFullYear(), f.getMonth() + m, Math.min(f.getDate(), laatste));
            }
            else if (e.key === 'Home') staat.focus = dag(staat.focus, -((staat.focus.getDay() + 6) % 7));
            else if (e.key === 'End') staat.focus = dag(staat.focus, 6 - ((staat.focus.getDay() + 6) % 7));
            else return;                                   // Enter en spatie doet de knop zelf
            e.preventDefault(); e.stopPropagation();
            teken(); plaats();
        });
        teken(); plaats();
        document.addEventListener('mousedown', buiten, true);
        window.addEventListener('scroll', schuift, true);
        window.addEventListener('resize', weg);
        window.addEventListener('blur', weg);
    }

    // ---- gewone datumvelden van de browser ----
    function veld(el) {
        return el instanceof HTMLInputElement && el.type === 'date' && !el.disabled && !el.readOnly && !el.closest('[data-geen-kalender]');
    }
    function openVeld(el) {
        open(el, el.value, w => {
            if (el.value === w) return;
            el.value = w;
            el.dispatchEvent(new Event('input', { bubbles: true }));
            el.dispatchEvent(new Event('change', { bubbles: true }));
        }, { min: el.min, max: el.max, leeg: !el.required });
    }
    document.addEventListener('click', e => {
        const el = e.target;
        if (!veld(el)) return;
        const r = el.getBoundingClientRect();
        if (e.clientX < r.right - 26) return;              // alleen het kalenderteken rechts; de rest is typen
        e.preventDefault();
        if (pop && staat.anker === el) sluit(true); else openVeld(el);
    }, true);
    document.addEventListener('keydown', e => {
        if (!veld(e.target)) return;
        if (e.key === 'F4' || (e.altKey && e.key === 'ArrowDown')) { e.preventDefault(); e.stopPropagation(); openVeld(e.target); }
    }, true);

    window.mdeKalender = { open, sluit: () => sluit(false), week };
})();
