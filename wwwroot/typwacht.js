// Geen letters kwijt bij typen op een trage verbinding (melding Gerard 14-12-2026).
// Veel velden sturen elke toets naar de server (value + @oninput). De server stuurt dan de tekst terug zoals hij die
// op dat moment kende. Komt dat antwoord pas binnen als je al verder getypt hebt, dan zette het de tekst terug naar
// die oudere stand en waren de letters ertussen weg ("deuren open" werd "dee pn").
// Hier: zolang je in een veld typt, wordt een antwoord dat precies een eerdere typstand van dat veld is, niet meer in
// het veld gezet. Het laatste antwoord is gelijk aan wat er staat, dus server en scherm blijven gelijk.
// Niet tegengehouden: een andere tekst dan een eerdere typstand (de server maakt het veld leeg of vult iets in), een
// wijziging terwijl het veld de cursor niet heeft, wat een eigen script tijdens het typen doet (invoerfilter.js), en
// alles na Enter, Esc of het verlaten van het veld.
(function () {
    'use strict';
    var GELDIG = 5000;                      // ms: zo lang telt een typstand als "kan nog als oud antwoord terugkomen"
    var standen = new WeakMap();            // veld -> [{ v: tekst, t: tijdstip }]

    function isVeld(el) { return el && (el.tagName === 'INPUT' || el.tagName === 'TEXTAREA'); }

    // na de andere scripts (invoerfilter.js staat eerder in de pagina): de tekst is dan al opgeschoond
    document.addEventListener('input', function (e) {
        var el = e.target;
        if (!isVeld(el)) return;
        var nu = Date.now(), h = standen.get(el);
        if (!h) { h = []; standen.set(el, h); }
        while (h.length > 0 && (nu - h[0].t > GELDIG || h.length > 200)) h.shift();
        h.push({ v: el.value, t: nu });
    }, true);

    function vergeet(e) { if (isVeld(e.target)) standen.delete(e.target); }
    document.addEventListener('focusout', vergeet, true);
    document.addEventListener('keydown', function (e) { if (e.key === 'Enter' || e.key === 'Escape') vergeet(e); }, true);

    ['HTMLInputElement', 'HTMLTextAreaElement'].forEach(function (naam) {
        var proto = window[naam] && window[naam].prototype;
        var echt = proto && Object.getOwnPropertyDescriptor(proto, 'value');
        if (!echt || !echt.set || !echt.get) return;
        Object.defineProperty(proto, 'value', {
            configurable: true, enumerable: echt.enumerable, get: echt.get,
            set: function (v) {
                if (verouderd(this, v, echt)) return;
                echt.set.call(this, v);
            }
        });
    });

    function verouderd(el, v, echt) {
        var h = standen.get(el);
        if (!h || h.length < 2 || document.activeElement !== el) return false;
        // een script dat tijdens de toets zelf de tekst aanpast (invoerfilter.js) gaat gewoon door
        var ev = window.event;
        if (ev && (ev.type === 'input' || ev.type === 'beforeinput' || ev.type === 'keydown' || ev.type === 'keyup' || ev.type === 'paste' || ev.type === 'change')) return false;
        var nieuw = v === null || v === undefined ? '' : String(v), nu = echt.get.call(el);
        if (nieuw === nu) return false;
        if (h[h.length - 1].v !== nu) return false;         // het veld is intussen al door iets anders veranderd
        var tijd = Date.now();
        for (var i = 0; i < h.length - 1; i++) if (h[i].v === nieuw && tijd - h[i].t <= GELDIG) return true;
        return false;
    }
})();
