// Verversen bij terugkeer (wens Peter 11-12-2026): kom je terug in dit tabblad of venster, bijvoorbeeld na het bewerken
// van een artikel in een ander tabblad, dan wordt elke knop met data-ververs-bij-terugkeer aangeklikt. Zo'n (verborgen)
// knop haalt de gegevens van zijn venster opnieuw op. Hooguit een keer per seconde.
(function () {
    var laatst = 0;
    function ververs() {
        if (document.visibilityState !== 'visible') return;
        var nu = Date.now();
        if (nu - laatst < 1000) return;
        var knoppen = document.querySelectorAll('[data-ververs-bij-terugkeer]');
        if (knoppen.length === 0) return;
        laatst = nu;
        Array.prototype.forEach.call(knoppen, function (k) { k.click(); });
    }
    document.addEventListener('visibilitychange', ververs);
    window.addEventListener('focus', ververs);
})();
