// Light/dark switch: changes the colours at once and keeps the choice in a cookie.
(function () {
  document.querySelectorAll('.theme-btn').forEach(function (button) {
    button.addEventListener('click', function (event) {
      event.preventDefault();
      var theme = button.value;
      document.documentElement.setAttribute('data-theme', theme);
      var meta = document.querySelector('meta[name="color-scheme"]');
      if (meta) meta.content = theme;
      try {
        document.cookie = 'imla_theme=' + theme + '; path=/; max-age=31536000; samesite=lax' +
          (location.protocol === 'https:' ? '; secure' : '');
      } catch (e) { /* cookies blocked: the choice lasts for this page only */ }
      var other = document.querySelector('.theme-btn:not([value="' + theme + '"])');
      if (other) other.focus();
    });
  });
})();

// Picking a suggestion fills the box and shows its sources; typing clears the pick.
(function () {
  var box = document.getElementById('instead-word');
  if (!box) return;
  var radios = document.querySelectorAll('input[name="pick"]');
  function showMeaning(index) {
    document.querySelectorAll('[data-meaning]').forEach(function (m) {
      m.hidden = m.getAttribute('data-meaning') !== String(index);
    });
  }
  radios.forEach(function (radio, i) {
    radio.addEventListener('change', function () {
      box.value = radio.value;
      showMeaning(i);
    });
  });
  box.addEventListener('input', function () {
    var match = -1;
    radios.forEach(function (radio, i) {
      radio.checked = radio.value === box.value;
      if (radio.checked) match = i;
    });
    showMeaning(match);
  });
})();
