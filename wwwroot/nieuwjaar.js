// Nieuwjaar (wens Peter, 3-12-2026): vuurwerk over het scherm met "Gelukkig nieuwjaar". Vanzelf, één keer per jaar per
// browser (localStorage "nieuwjaar-gezien" = het jaar), in de eerste twee weken van januari, bij het openen van de app.
// Een klik of Esc sluit het; anders stopt het na ongeveer een kwart minuut. Het is een verrassing: niet in Nieuw.
// Proberen buiten januari: dubbelklik op het MDE-logo, alleen als het logo het kenmerk data-nj-proef heeft
// (MainLayout.razor zet dat alleen voor Directie); dat telt niet als "gezien".
window.mdeNieuwjaar = (function () {
    var DUUR = 16000;                       // ms vuurwerk; daarna dooft het uit
    var laag = null, doek = null, lus = 0, stopTimer = 0;
    var pijlen = [], vonken = [], begin = 0, volgende = 0, vorige = 0;

    function inPeriode(d) { return d.getMonth() === 0 && d.getDate() <= 14; }
    function gezien(jaar) { try { return localStorage.getItem('nieuwjaar-gezien') === String(jaar); } catch (e) { return true; } }
    function onthoud(jaar) { try { localStorage.setItem('nieuwjaar-gezien', String(jaar)); } catch (e) { } }
    function rustig() { try { return window.matchMedia('(prefers-reduced-motion: reduce)').matches; } catch (e) { return false; } }

    function maat() {
        if (!doek) return;
        doek.width = window.innerWidth; doek.height = window.innerHeight;
    }

    // een pijl stijgt op tot zijn hoogte en spat dan uiteen in vonken
    function schiet() {
        var b = doek.width, h = doek.height;
        pijlen.push({
            x: b * (0.12 + Math.random() * 0.76), y: h + 5,
            vx: (Math.random() - 0.5) * 1.6, vy: -(h * 0.011 + Math.random() * h * 0.006),
            doel: h * (0.12 + Math.random() * 0.4),
            kleur: Math.floor(Math.random() * 360)
        });
    }
    function knal(p) {
        var n = 70 + Math.floor(Math.random() * 60), kracht = 2.2 + Math.random() * 3.2;
        var tweede = (p.kleur + 30 + Math.random() * 120) % 360;
        for (var i = 0; i < n; i++) {
            var hoek = Math.random() * Math.PI * 2, v = kracht * (0.35 + Math.random() * 0.75);
            vonken.push({
                x: p.x, y: p.y, vx: Math.cos(hoek) * v, vy: Math.sin(hoek) * v,
                leven: 1, af: 0.008 + Math.random() * 0.012,
                kleur: Math.random() < 0.7 ? p.kleur : tweede
            });
        }
    }

    function teken(nu) {
        lus = 0;
        if (!doek) return;
        var c = doek.getContext('2d'), h = doek.height;
        // stappen in eenheden van 1/60 s, zodat het op een traag scherm even snel gaat
        var dt = Math.min((nu - vorige) / 16.7, 4) || 1;
        vorige = nu;
        // niet wissen maar laten vervagen: dat geeft de staarten
        c.globalCompositeOperation = 'destination-out';
        c.fillStyle = 'rgba(0,0,0,0.18)';
        c.fillRect(0, 0, doek.width, h);
        c.globalCompositeOperation = 'lighter';

        var bezig = nu - begin < DUUR;
        if (bezig && nu >= volgende) {
            schiet();
            if (Math.random() < 0.35) schiet();
            volgende = nu + 260 + Math.random() * 620;
        }

        for (var i = pijlen.length - 1; i >= 0; i--) {
            var p = pijlen[i];
            p.x += p.vx * dt; p.y += p.vy * dt; p.vy += 0.05 * dt;
            c.fillStyle = 'hsl(' + p.kleur + ',100%,80%)';
            c.fillRect(p.x - 1, p.y - 1, 2.5, 2.5);
            if (p.y <= p.doel || p.vy >= 0) { knal(p); pijlen.splice(i, 1); }
        }
        for (var j = vonken.length - 1; j >= 0; j--) {
            var s = vonken[j];
            var rem = Math.pow(0.985, dt);
            s.x += s.vx * dt; s.y += s.vy * dt; s.vy += 0.035 * dt; s.vx *= rem; s.vy *= rem; s.leven -= s.af * dt;
            if (s.leven <= 0) { vonken.splice(j, 1); continue; }
            c.fillStyle = 'hsla(' + s.kleur + ',100%,' + (55 + s.leven * 25) + '%,' + s.leven + ')';
            c.beginPath(); c.arc(s.x, s.y, 1.1 + s.leven * 1.3, 0, Math.PI * 2); c.fill();
        }

        if (!bezig && pijlen.length === 0 && vonken.length === 0) { stop(); return; }
        lus = requestAnimationFrame(teken);
    }

    function toets(e) { if (e.key === 'Escape') stop(); }

    function start() {
        if (laag) return;
        laag = document.createElement('div');
        laag.className = 'nieuwjaar';
        laag.setAttribute('role', 'dialog');
        laag.setAttribute('aria-label', 'Gelukkig nieuwjaar');
        laag.title = 'Klik om te sluiten';
        var tekst = document.createElement('div');
        tekst.className = 'nieuwjaar-tekst';
        var groot = document.createElement('div'); groot.className = 'nieuwjaar-groot'; groot.textContent = 'Gelukkig nieuwjaar';
        var jaar = document.createElement('div'); jaar.className = 'nieuwjaar-jaar';
        var nu = new Date();
        // in december (proberen) hoort het volgende jaar erbij
        jaar.textContent = String(nu.getMonth() >= 6 ? nu.getFullYear() + 1 : nu.getFullYear());
        tekst.appendChild(groot); tekst.appendChild(jaar);
        laag.addEventListener('click', stop);
        document.addEventListener('keydown', toets);

        if (rustig()) {
            // wie beweging heeft uitgezet krijgt alleen de wens
            laag.appendChild(tekst);
            document.body.appendChild(laag);
            stopTimer = setTimeout(stop, 7000);
            return;
        }
        doek = document.createElement('canvas');
        laag.appendChild(doek); laag.appendChild(tekst);
        document.body.appendChild(laag);
        maat();
        window.addEventListener('resize', maat);
        pijlen = []; vonken = [];
        begin = performance.now(); volgende = begin + 300; vorige = begin;
        lus = requestAnimationFrame(teken);
        stopTimer = setTimeout(stop, DUUR + 9000);      // vangnet als het tabblad op de achtergrond stond
    }

    function stop() {
        if (!laag) return;
        if (lus) cancelAnimationFrame(lus);
        lus = 0;
        clearTimeout(stopTimer);
        window.removeEventListener('resize', maat);
        document.removeEventListener('keydown', toets);
        var weg = laag;
        laag = null; doek = null; pijlen = []; vonken = [];
        weg.classList.add('weg');
        setTimeout(function () { if (weg.parentNode) weg.parentNode.removeChild(weg); }, 700);
    }

    // vanzelf: de eerste twee weken van januari, één keer per jaar in deze browser
    function vanzelf() {
        var nu = new Date();
        if (!inPeriode(nu) || gezien(nu.getFullYear())) return;
        onthoud(nu.getFullYear());
        setTimeout(start, 1500);
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', vanzelf); else vanzelf();

    // proberen: dubbelklik op het logo (alleen met data-nj-proef)
    document.addEventListener('dblclick', function (e) {
        var logo = e.target && e.target.closest ? e.target.closest('a.logo[data-nj-proef]') : null;
        if (!logo) return;
        e.preventDefault();
        start();
    });

    return { start: start, stop: stop };
})();
