// Kerst in de app (wens Peter, 2-12-2026): een kerstmuts op het logo, zachte sneeuw en een slinger met lampjes onder de
// bovenbalk. Alleen van 1 december tot en met 1 januari (html.kerst-tijd, gezet in App.razor), en per browser uit te
// zetten met het sneeuwvlokje naast de themaknop (localStorage "kerst" = aan | uit). Op een gedeelde werkplek en bij
// "minder beweging" in Windows staat het uit tot iemand het aanzet. De muts en de lampjes zijn alleen opmaak
// (app.css, html.kerst); hier staan de sneeuw, de schakelaar en het knipperen van de lampjes als er iets bewaard is.
window.mdeKerst = (function () {
    var html = document.documentElement;
    var doek = null, vlokken = [], lus = 0, flitsTot = 0;

    function tijd() { return html.classList.contains('kerst-tijd'); }
    function keuze() { try { return localStorage.getItem('kerst') || ''; } catch (e) { return ''; } }
    function aan() { return html.classList.contains('kerst'); }

    // ----- sneeuw: een doek over de hele pagina dat geen klikken opvangt -----
    function maat() {
        if (!doek) return;
        doek.width = window.innerWidth; doek.height = window.innerHeight;
    }
    function nieuweVlok(boven) {
        return {
            x: Math.random() * window.innerWidth,
            y: boven ? -10 : Math.random() * window.innerHeight,
            r: 1.2 + Math.random() * 2.6,              // straal
            v: 0.35 + Math.random() * 0.9,             // valsnelheid
            z: Math.random() * Math.PI * 2,            // waar hij is in zijn zwaai
            d: 0.25 + Math.random() * 0.45             // dekking
        };
    }
    function teken() {
        lus = 0;
        if (!doek || !aan()) return;
        if (!document.hidden) {
            var c = doek.getContext('2d'), b = doek.width, h = doek.height;
            // op een lichte achtergrond is witte sneeuw niet te zien: daar een zacht ijsblauw
            var kleur = html.dataset.thema === 'donker' ? '255,255,255' : '120,160,205';
            c.clearRect(0, 0, b, h);
            for (var i = 0; i < vlokken.length; i++) {
                var f = vlokken[i];
                f.y += f.v; f.z += 0.012; f.x += Math.sin(f.z) * 0.35;
                if (f.y > h + 6 || f.x < -10 || f.x > b + 10) { vlokken[i] = f = nieuweVlok(true); }
                c.beginPath(); c.arc(f.x, f.y, f.r, 0, 6.2832);
                c.fillStyle = 'rgba(' + kleur + ',' + f.d + ')'; c.fill();
            }
        }
        lus = requestAnimationFrame(teken);
    }
    function sneeuwAan() {
        if (doek) return;
        doek = document.createElement('canvas');
        doek.className = 'kerst-sneeuw'; doek.setAttribute('aria-hidden', 'true');
        document.body.appendChild(doek);
        maat();
        // niet te veel: het moet rustig blijven, ook op een groot scherm
        var n = Math.max(25, Math.min(70, Math.round(window.innerWidth / 26)));
        vlokken = []; for (var i = 0; i < n; i++) vlokken.push(nieuweVlok(false));
        if (!lus) lus = requestAnimationFrame(teken);
    }
    function sneeuwUit() {
        if (lus) { cancelAnimationFrame(lus); lus = 0; }
        if (doek) { doek.remove(); doek = null; }
        vlokken = [];
    }

    function zet(nu) {
        html.classList.toggle('kerst', nu);
        if (nu) sneeuwAan(); else sneeuwUit();
        var knop = document.querySelector('.kerstknop');
        if (knop) knop.title = nu ? 'Kerst uitzetten (sneeuw, muts en lampjes)' : 'Kerst aanzetten (sneeuw, muts en lampjes)';
    }

    // De lampjes knipperen even als er iets bewaard is: de app toont dan een groene melding (.melding.ok).
    function flits() {
        if (!aan()) return;
        var nu = Date.now();
        if (nu < flitsTot) return;
        flitsTot = nu + 2200;
        html.classList.add('kerst-flits');
        setTimeout(function () { html.classList.remove('kerst-flits'); }, 2200);
    }
    function isBewaard(n) {
        return n.nodeType === 1 && ((n.matches && n.matches('.melding.ok')) || (n.querySelector && n.querySelector('.melding.ok')));
    }

    function begin() {
        if (!tijd()) return;
        window.addEventListener('resize', maat);
        new MutationObserver(function (lijst) {
            for (var i = 0; i < lijst.length; i++)
                for (var j = 0; j < lijst[i].addedNodes.length; j++)
                    if (isBewaard(lijst[i].addedNodes[j])) { flits(); return; }
        }).observe(document.body, { childList: true, subtree: true });

        var k = keuze();
        if (k) { zet(k === 'aan'); return; }
        // geen keuze gemaakt: aan, behalve op een gedeelde werkplek (staat op de knop) en bij "minder beweging".
        // De knop komt pas als de app getekend is; tot dan nog even niets.
        var rustig = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
        var pogingen = 0;
        (function wacht() {
            var knop = document.querySelector('.kerstknop');
            if (!knop && ++pogingen < 60) { setTimeout(wacht, 500); return; }
            if (keuze()) return;
            zet(!rustig && !(knop && knop.dataset.werkplek === '1'));
        })();
    }

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', begin); else begin();

    return {
        /** Het sneeuwvlokje naast de themaknop: aan of uit, onthouden in deze browser. */
        wissel: function () {
            if (!tijd()) return;
            var nu = !aan();
            try { localStorage.setItem('kerst', nu ? 'aan' : 'uit'); } catch (e) { }
            zet(nu);
        },
        flits: flits
    };
})();
