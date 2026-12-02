(function () {
  'use strict';
  var form = document.getElementById('payform');
  if (!form) return;

  var fmt = function (n) { return n.toLocaleString('vi-VN') + ' đ'; };

  // Đếm ngược thời gian giữ ghế
  var left = +form.dataset.seconds;
  var clock = document.getElementById('clock'), box = document.getElementById('timer');
  var tick = function () {
    if (left <= 0) { location.href = form.dataset.expired; return; }
    var m = Math.floor(left / 60), s = left % 60;
    clock.textContent = (m < 10 ? '0' : '') + m + ':' + (s < 10 ? '0' : '') + s;
    box.classList.toggle('urgent', left <= 60);
    left--;
  };
  tick(); setInterval(tick, 1000);

  // Tổng tiền = tiền vé - giảm giá + F&B (chỉ để hiển thị; máy chủ tính lại khi thanh toán)
  var total = document.getElementById('total');
  var sub = +total.dataset.subtotal;
  var discount = 0;
  var promo = document.getElementById('promo'), msg = document.getElementById('promomsg');

  function fnbSum() {
    var sum = 0;
    form.querySelectorAll('.fnb-row').forEach(function (row) {
      var qty = +row.querySelector('input.qty').value || 0;
      sum += qty * (+row.dataset.price);
    });
    return sum;
  }
  function refreshTotals() {
    var f = fnbSum();
    document.getElementById('fnbrow').classList.toggle('hide', f === 0);
    document.getElementById('fnb').textContent = fmt(f);
    document.getElementById('discrow').classList.toggle('hide', discount === 0);
    document.getElementById('disc').textContent = '-' + fmt(discount);
    var t = sub - discount + f;
    total.textContent = fmt(t);

    // Thanh toán bằng Ví AOV: báo ngay nếu số dư không đủ (máy chủ vẫn kiểm tra lại khi thanh toán)
    var wallet = document.getElementById('paywallet'), warn = document.getElementById('walletwarn');
    if (wallet && warn) {
      var short = wallet.checked && t > (+wallet.dataset.balance || 0);
      warn.classList.toggle('hide', !short);
      var submitBtn = form.querySelector('button[type="submit"]');
      if (submitBtn) submitBtn.disabled = short;
    }
  }

  form.querySelectorAll('input[name="paymentMethod"]').forEach(function (r) {
    r.addEventListener('change', refreshTotals);
  });

  form.querySelectorAll('.fnb-row').forEach(function (row) {
    var input = row.querySelector('input.qty'), max = +input.max || 20;
    row.querySelector('[data-step="1"]').addEventListener('click', function () { input.value = Math.min(max, (+input.value || 0) + 1); refreshTotals(); });
    row.querySelector('[data-step="-1"]').addEventListener('click', function () { input.value = Math.max(0, (+input.value || 0) - 1); refreshTotals(); });
  });

  var apply = document.getElementById('apply');
  document.querySelectorAll('[data-fill]').forEach(function (b) {
    b.addEventListener('click', function () { promo.value = b.dataset.fill; apply.click(); });
  });
  promo.addEventListener('input', function () { msg.textContent = ''; discount = 0; refreshTotals(); });
  promo.addEventListener('keydown', function (e) { if (e.key === 'Enter') { e.preventDefault(); apply.click(); } });

  apply.addEventListener('click', function () {
    var code = promo.value.trim(); if (!code) return;
    var fd = new FormData(form);
    fd.set('code', code);
    fetch(form.dataset.url, { method: 'POST', body: fd, credentials: 'same-origin' })
      .then(function (r) { return r.json(); })
      .then(function (d) {
        msg.textContent = d.message || ''; msg.className = 'msg ' + (d.ok ? 'ok' : 'bad');
        discount = d.ok ? d.discount : 0;
        refreshTotals();
      })
      .catch(function () { msg.textContent = 'Không kiểm tra được mã lúc này, vui lòng thử lại.'; msg.className = 'msg bad'; });
  });

  // Chống bấm thanh toán hai lần
  form.addEventListener('submit', function () {
    var btn = form.querySelector('button[type="submit"]');
    if (btn) setTimeout(function () { btn.disabled = true; }, 0);
  });

  refreshTotals();
})();
