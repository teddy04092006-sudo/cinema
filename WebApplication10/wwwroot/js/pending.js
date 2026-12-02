(function () {
  'use strict';
  var page = document.getElementById('pendingpage');
  if (!page) return;

  // Đồng hồ giữ ghế từng đơn
  var cds = Array.prototype.slice.call(page.querySelectorAll('.cd'));
  setInterval(function () {
    cds.forEach(function (c) {
      var n = +c.dataset.left - 1; c.dataset.left = n;
      if (n <= 0) { c.textContent = 'Hết hạn'; c.classList.add('expired'); return; }
      var m = Math.floor(n / 60), s = n % 60;
      c.textContent = m + ':' + (s < 10 ? '0' : '') + s;
      c.classList.toggle('urgent', n <= 60);
    });
  }, 1000);

  // Tự tải lại khi có đơn mới hoặc khách vừa báo đã chuyển khoản
  var total = +page.dataset.total, submitted = +page.dataset.submitted, url = page.dataset.countUrl;
  setInterval(function () {
    if (document.hidden) return;
    fetch(url, { credentials: 'same-origin', headers: { 'Accept': 'application/json' } })
      .then(function (r) { return r.ok ? r.json() : null; })
      .then(function (d) {
        if (!d) return;
        if (d.submitted > submitted || d.total > total) {
          var t = document.querySelector('.toasts');
          if (t) {
            var n = document.createElement('div'); n.className = 'toast ok';
            n.innerHTML = '<i class="fa fa-bell"></i><span>Có đơn mới cần xử lý, đang cập nhật…</span>'; t.appendChild(n);
          }
          setTimeout(function () { location.reload(); }, 900);
        } else { total = d.total; submitted = d.submitted; }
      }).catch(function () {});
  }, 5000);
})();
