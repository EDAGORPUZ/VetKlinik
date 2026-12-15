// Onay penceresi: data-onay="..." yazılan formlar gönderilmeden önce kullanıcıya sorulur.
// Tarayıcının confirm() kutusu yerine sitenin kendi penceresi (Bootstrap modal) kullanılır.
document.addEventListener('submit', e => {
    const form = e.target;
    if (!form.dataset.onay || form.dataset.onaylandi) return;
    e.preventDefault();

    const pencere = document.getElementById('onayPenceresi');
    const evet = document.getElementById('onayEvet');
    document.getElementById('onayMetni').textContent = form.dataset.onay;
    evet.textContent = form.dataset.onayDugme || 'Evet';
    evet.onclick = () => {
        form.dataset.onaylandi = '1';
        form.requestSubmit();
    };
    bootstrap.Modal.getOrCreateInstance(pencere).show();
});
