// The two decks are a visual model. The demo never intercepts key events.
const rows = [
  ['Esc', ...'1234567890', 'Back'],
  ['Tab', ...'QWERTYUIOP', '['],
  ['Caps', ...'ASDFGHJKL', 'Enter'],
  ['Shift', ...'ZXCVBNM', ',', '.', 'Shift'],
  ['Ctrl', 'Fn', 'Alt', '', 'Alt', 'Fn', 'Ctrl'],
];

for (const keys of document.querySelectorAll('.keys')) {
  const external = keys.closest('.outer');
  for (const labels of rows) {
    const row = document.createElement('div');
    for (const label of labels) {
      const key = document.createElement(/^[A-Z,]$/.test(label) ? 'i' : 'span');
      key.className = label === '' ? 'space' : label.length > 1 ? 'wide' : '';
      key.textContent = label || (external ? '蓝牙键盘' : '内置键盘');
      row.append(key);
    }
    keys.append(row);
  }
}

const toggle = document.querySelector('#switch');
toggle.hidden = false;
toggle.addEventListener('click', () => {
  const locked = document.querySelector('.demo').classList.toggle('locked');
  toggle.setAttribute('aria-checked', String(locked));
  document.querySelector('#state').textContent = locked ? '已关闭输入' : '可正常输入';
});
