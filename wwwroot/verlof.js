// Verlofkalender: een aanvraag die nog openstaat met de muis verschuiven (wens Peter, 4-12-2026). Pak het begin (de
// linkerrand van de eerste dag), het eind (de rechterrand van de laatste dag) of het midden (de hele periode). Tijdens
// het slepen laat een kader zien waar hij komt; bij loslaten gaat het aantal dagen naar de pagina (VerlofVersleept),
// die controleert en opslaat. Niet verschoven = een gewone klik (het venster van de aanvraag).
// Een blokje dat versleept mag worden heeft data-vl-id, data-vl-d (zijn dag in beeld, vanaf 0), data-vl-v en data-vl-t
// (de eerste en de laatste dag van de aanvraag, geteld vanaf de eerste dag in beeld; kan buiten beeld liggen).
window.mdeVerlof = (function () {
    var pagina = null;          // de .NET-pagina
    var sleep = null;           // wat er nu versleept wordt

    function rand(blok, x) {
        // welk deel is gepakt: 'b' begin, 'e' eind, 'g' geheel
        var r = blok.getBoundingClientRect();
        var zone = Math.max(3, Math.min(7, r.width / 3));
        var d = +blok.dataset.vlD, v = +blok.dataset.vlV, t = +blok.dataset.vlT;
        if (d === v && x - r.left <= zone) return 'b';
        if (d === t && r.right - x <= zone) return 'e';
        return 'g';
    }

    function teken() {
        var s = sleep;
        var v = s.v + (s.wat === 'e' ? 0 : s.delta), t = s.t + (s.wat === 'b' ? 0 : s.delta);
        var links = Math.max(s.nul + v * s.breed, s.nul), rechts = Math.min(s.nul + (t + 1) * s.breed, s.nul + s.dagen * s.breed);
        s.kader.style.left = (links - s.rijLinks) + 'px';
        s.kader.style.width = Math.max(0, rechts - links) + 'px';
    }

    function beweeg(e) {
        if (!sleep) return;
        var s = sleep;
        var delta = Math.round((e.clientX - s.x) / s.breed);
        // het begin niet voorbij het eind en omgekeerd
        if (s.wat === 'b') delta = Math.min(delta, s.t - s.v);
        if (s.wat === 'e') delta = Math.max(delta, s.v - s.t);
        if (delta === s.delta) return;
        s.delta = delta;
        if (!s.kader && delta !== 0) {
            s.kader = document.createElement('div');
            s.kader.className = 'vl-sleepkader';
            s.rij.appendChild(s.kader);
            document.body.classList.add('vl-sleept', s.wat === 'g' ? 'vl-sleept-g' : 'vl-sleept-r');
        }
        if (s.kader) teken();
    }

    function klaar(e) {
        if (!sleep) return;
        var s = sleep; sleep = null;
        document.removeEventListener('pointermove', beweeg, true);
        document.removeEventListener('pointerup', klaar, true);
        document.removeEventListener('pointercancel', klaar, true);
        document.removeEventListener('keydown', toets, true);
        document.body.classList.remove('vl-sleept', 'vl-sleept-g', 'vl-sleept-r');
        var gesleept = !!s.kader;
        if (s.kader) s.kader.remove();
        if (!gesleept) return;                                   // niet bewogen: de klik opent gewoon het venster
        // de klik die op het loslaten volgt hoort bij het slepen: niet het venster openen
        var slik = function (ev) { ev.stopPropagation(); ev.preventDefault(); };
        document.addEventListener('click', slik, true);
        setTimeout(function () { document.removeEventListener('click', slik, true); }, 0);
        if (e && e.type === 'pointerup' && s.delta !== 0 && pagina)
            pagina.invokeMethodAsync('VerlofVersleept', s.id, s.wat === 'e' ? 0 : s.delta, s.wat === 'b' ? 0 : s.delta);
    }

    function toets(e) { if (e.key === 'Escape') klaar(null); }

    document.addEventListener('pointerdown', function (e) {
        if (e.button !== 0 || !e.target.closest) return;
        var blok = e.target.closest('.vl-blok[data-vl-id]');
        if (!blok) return;
        var cel = blok.closest('.vl-dag'), rij = blok.closest('.vl-rij');
        if (!cel || !rij) return;
        var c = cel.getBoundingClientRect(), d = +blok.dataset.vlD;
        sleep = {
            id: +blok.dataset.vlId, wat: rand(blok, e.clientX), x: e.clientX, delta: 0,
            v: +blok.dataset.vlV, t: +blok.dataset.vlT, breed: c.width, nul: c.left - d * c.width,
            dagen: rij.querySelectorAll('.vl-dag').length, rij: rij, rijLinks: rij.getBoundingClientRect().left, kader: null
        };
        e.preventDefault();                                      // geen tekst selecteren tijdens het slepen
        document.addEventListener('pointermove', beweeg, true);
        document.addEventListener('pointerup', klaar, true);
        document.addEventListener('pointercancel', klaar, true);
        document.addEventListener('keydown', toets, true);
    }, true);

    // de muisaanwijzer laat zien wat je pakt: de rand (begin of eind) of de hele balk
    document.addEventListener('mousemove', function (e) {
        if (sleep || !e.target.closest) return;
        var blok = e.target.closest('.vl-blok[data-vl-id]');
        if (blok) blok.style.cursor = rand(blok, e.clientX) === 'g' ? 'grab' : 'ew-resize';
    }, true);

    return { koppel: function (ref) { pagina = ref; }, los: function () { pagina = null; } };
})();
