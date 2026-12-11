// Het grote plaatje bij een miniatuur (.mat-mini > .mat-groot) op de materiaallijst en in de Orderbatch.
// Het plaatje staat position: fixed, zodat de tabel of het kader eromheen het niet afsnijdt (melding Peter 11-12-2026);
// hier krijgt het zijn plek naast de miniatuur, en het blijft binnen het venster.
document.addEventListener('mouseover', function (e) {
    var mini = e.target && e.target.closest ? e.target.closest('.mat-mini') : null;
    if (!mini) return;
    var groot = mini.querySelector('.mat-groot');
    if (!groot) return;
    var r = mini.getBoundingClientRect();
    var maat = groot.offsetHeight || 240;
    var links = r.right + 6;
    if (links + maat > window.innerWidth - 8) links = Math.max(8, r.left - maat - 6);
    var boven = Math.max(8, Math.min(r.top - maat / 3, window.innerHeight - maat - 8));
    groot.style.left = links + 'px';
    groot.style.top = boven + 'px';
});
