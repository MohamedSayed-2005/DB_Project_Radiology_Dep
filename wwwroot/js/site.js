const menu = document.querySelector('.menu');
menu.addEventListener('click', () => {
    const expanded = document.querySelector('#nav').classList.toggle('open');
    menu.setAttribute('aria-expanded', String(expanded));
});
document.querySelectorAll('form[data-confirm]').forEach(form => {
    form.addEventListener('submit', event => {
        if (!window.confirm(form.dataset.confirm)) event.preventDefault();
    });
});
