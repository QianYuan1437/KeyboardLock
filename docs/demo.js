for (const keys of document.querySelectorAll('.keys')) {
  for (let n = 0; n < 27; n++) keys.append(document.createElement('i'));
}
const toggle = document.querySelector('#switch');
toggle.hidden = false;
toggle.addEventListener('click', () => {
  const locked = document.querySelector('.demo').classList.toggle('locked');
  toggle.setAttribute('aria-checked', String(locked));
  document.querySelector('#state').textContent = locked ? '已关闭输入' : '可正常输入';
});
