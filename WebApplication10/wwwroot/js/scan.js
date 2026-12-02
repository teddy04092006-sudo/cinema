(function () {
  'use strict';
  var form = document.getElementById('scanform');
  if (!form) return;
  var input = document.getElementById('code'), out = document.getElementById('scanout'), log = document.getElementById('scanlog');
  var token = form.querySelector('input[name="__RequestVerificationToken"]');

  function esc(s) { var d = document.createElement('div'); d.textContent = s == null ? '' : s; return d.innerHTML; }

  form.addEventListener('submit', function (e) {
    e.preventDefault();
    var code = input.value.trim();
    if (!code) return;
    input.disabled = true;
    // Trang này dùng đúng API công khai POST /api/v1/tickets/verify
    fetch(form.dataset.api, {
      method: 'POST', credentials: 'same-origin',
      headers: { 'Content-Type': 'application/json', 'Accept': 'application/json', 'RequestVerificationToken': token ? token.value : '' },
      body: JSON.stringify({ code: code })
    })
      .then(function (r) { return r.json().then(function (d) { return { status: r.status, d: d }; }); })
      .then(function (res) {
        var d = res.d, t = d.ticket;
        out.className = 'scan-result ' + (d.valid ? 'ok' : 'bad');
        var html = '<h3>' + (d.valid ? '<i class="fa fa-check-circle"></i> HỢP LỆ' : '<i class="fa fa-times-circle"></i> KHÔNG HỢP LỆ') + '</h3><p>' + esc(d.message) + '</p>';
        if (t) {
          html += '<div class="scan-grid"><div><small>Phim</small><b>' + esc(t.movie) + '</b></div>' +
            '<div><small>Ghế</small><b>' + esc(t.seat) + '</b></div>' +
            '<div><small>Phòng</small><b>' + esc(t.room) + '</b></div>' +
            '<div><small>Suất chiếu</small><b>' + esc(new Date(t.startTime).toLocaleString('vi-VN')) + '</b></div></div>';
        }
        out.innerHTML = html;
        var li = document.createElement('li');
        li.className = d.valid ? 'ok' : 'bad';
        li.textContent = new Date().toLocaleTimeString('vi-VN') + '  ' + code.toUpperCase() + '  ' + (d.valid ? 'OK' : d.code);
        log.insertBefore(li, log.firstChild);
        while (log.children.length > 12) log.removeChild(log.lastChild);
      })
      .catch(function () {
        out.className = 'scan-result bad';
        out.innerHTML = '<h3>Lỗi kết nối</h3><p>Không gọi được máy chủ, hãy thử lại.</p>';
      })
      .then(function () { input.disabled = false; input.value = ''; input.focus(); });
  });
  input.focus();
})();
