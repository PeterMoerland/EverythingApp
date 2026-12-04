// Muiswiel op een onderdeel met data-wiel-vast: de pagina schuift dan niet mee (het onderdeel doet zelf iets met het
// wiel, bv. een maand verder in de verlofkalender). Nodig omdat de browser een wiel-luisteraar op het document als
// "passief" behandelt: het tegenhouden vanuit Blazor (@onwheel:preventDefault) heeft dan geen effect.
document.addEventListener('wheel', function (e) {
    if (e.target && e.target.closest && e.target.closest('[data-wiel-vast]')) e.preventDefault();
}, { passive: false, capture: true });
