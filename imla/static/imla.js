// Picking a suggestion fills the box and shows its meaning; typing clears the pick.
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
