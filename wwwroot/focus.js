// De cursor staat bij het openen van een scherm meteen in het invoerveld, zodat je direct kunt typen (wens Peter,
// 4-12-2026). Geldt voor elk scherm, zonder code per pagina: na het wisselen van scherm zoekt dit het veld en zet de
// cursor erin. Volgorde: een veld met data-focus, dan het zoekveld (type search, "zoek" in de klasse of in de
// voorbeeldtekst), dan het eerste tekstveld. Een veld met data-geen-focus doet niet mee.
// Het doet niets als de cursor al ergens staat (een scherm dat zelf een veld kiest gaat voor), als je intussen zelf
// klikt of typt, op een aanraakscherm (anders springt het schermtoetsenbord open), of als het veld buiten beeld staat.
(function () {
    var WACHT = 3500;       // ms: zo lang wachten we na het wisselen op het veld (de gegevens komen later binnen)
    var pad = null, tot = 0, timer = null;

    function tekstveld(el) {
        if (el.tagName !== 'INPUT') return false;
        var t = (el.getAttribute('type') || 'text').toLowerCase();
        return t === 'text' || t === 'search';
    }
    function bruikbaar(el) {
        if (!tekstveld(el) || el.disabled || el.readOnly || el.hasAttribute('data-geen-focus')) return false;
        if (el.offsetParent === null) return false;                      // verborgen
        var r = el.getBoundingClientRect();
        return r.width > 0 && r.height > 0 && r.top >= 0 && r.bottom <= window.innerHeight;
    }
    function zoekveld(el) {
        var tekst = ((el.getAttribute('type') || '') + ' ' + (el.className || '') + ' ' + (el.getAttribute('placeholder') || '')).toLowerCase();
        return tekst.indexOf('zoek') >= 0 || tekst.indexOf('search') >= 0;
    }
    function kies() {
        var inhoud = document.querySelector('main.inhoud');
        if (!inhoud) return null;
        var velden = Array.prototype.filter.call(inhoud.querySelectorAll('input'), bruikbaar);
        if (velden.length === 0) return null;
        return velden.find(function (v) { return v.hasAttribute('data-focus'); })
            || velden.find(zoekveld)
            || velden[0];
    }
    function stop() { if (timer) { clearInterval(timer); timer = null; } }
    function probeer() {
        if (Date.now() > tot) { stop(); return; }
        var actief = document.activeElement;
        if (actief && actief !== document.body && actief !== document.documentElement) {
            // de cursor staat al in een veld (het scherm koos zelf): klaar. Een knop of link (het menu waar net op
            // geklikt is) telt niet.
            if (/^(INPUT|TEXTAREA|SELECT)$/.test(actief.tagName) || actief.isContentEditable) { stop(); return; }
        }
        var veld = kies();
        if (!veld) return;
        try { veld.focus({ preventScroll: true }); } catch (e) { }
        stop();
    }
    function gewisseld() {
        if (location.pathname === pad) return;                           // alleen ?project=… veranderd: zelfde scherm
        pad = location.pathname;
        if (window.matchMedia && window.matchMedia('(pointer: coarse)').matches) return;
        stop();
        tot = Date.now() + WACHT;
        timer = setInterval(probeer, 150);
    }

    // Blazor wisselt van scherm met history.pushState; de terugknop geeft popstate
    ['pushState', 'replaceState'].forEach(function (naam) {
        var oud = history[naam];
        history[naam] = function () {
            var uit = oud.apply(this, arguments);
            setTimeout(gewisseld, 0);
            return uit;
        };
    });
    window.addEventListener('popstate', function () { setTimeout(gewisseld, 0); });
    // zelf klikken of typen in het scherm: dan blijven we eraf (de klik op het menu komt vóór het wisselen)
    document.addEventListener('pointerdown', stop, true);
    document.addEventListener('keydown', stop, true);

    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', gewisseld); else gewisseld();
})();
