(function () {
  'use strict';
  var el = document.getElementById('qrwait');
  if (!el) return;

  var toast = function (msg, ok) {
    var box = document.querySelector('.toasts');
    if (!box) return;
    var t = document.createElement('div');
    t.className = 'toast ' + (ok ? 'ok' : 'bad');
    t.innerHTML = '<i class="fa ' + (ok ? 'fa-check-circle' : 'fa-exclamation-circle') + '"></i><span></span>';
    t.lastChild.textContent = msg;
    box.appendChild(t);
    setTimeout(function () { t.classList.add('leave'); setTimeout(function () { t.remove(); }, 320); }, 7000);
  };

  // Nhân viên vừa báo "chưa thấy tiền": hiện lời nhắn sau khi tải lại trang
  try {
    if (sessionStorage.getItem('payRejected')) {
      sessionStorage.removeItem('payRejected');
      toast('Nhân viên chưa nhận được khoản chuyển khoản của bạn. Vui lòng kiểm tra lại số tiền, nội dung rồi chuyển lại.', false);
    }
  } catch (e) {}

  // Đếm ngược hạn giữ ghế / thanh toán
  var left = +el.dataset.seconds;
  var clock = document.getElementById('clock'), box = document.getElementById('timer');
  var tick = function () {
    if (left <= 0) { location.reload(); return; }
    var m = Math.floor(left / 60), s = left % 60;
    clock.textContent = (m < 10 ? '0' : '') + m + ':' + (s < 10 ? '0' : '') + s;
    box.classList.toggle('urgent', left <= 60);
    left--;
  };
  tick(); setInterval(tick, 1000);

  // Hỏi trạng thái mỗi 3 giây. Vé chỉ xuất hiện khi nhân viên/quản lý đã xác nhận (status = Completed).
  var statusUrl = el.dataset.status, nextUrl = el.dataset.next, payStatus = el.dataset.paystatus || '';
  var redirecting = false;
  var poll = function () {
    if (redirecting || document.hidden) return;
    fetch(statusUrl, { credentials: 'same-origin', headers: { 'Accept': 'application/json' } })
      .then(function (r) { return r.ok ? r.json() : null; })
      .then(function (d) {
        if (!d || redirecting) return;
        if (d.status === 'Completed') {
          redirecting = true;
          el.classList.add('paid');
          toast('Đã xác nhận thanh toán. Đang mở vé của bạn…', true);
          setTimeout(function () { location.href = nextUrl; }, 1100);
        } else if (d.status !== 'Pending') {
          redirecting = true; location.reload();           // đơn đã bị hủy/hết hạn
        } else if (d.paymentStatus && d.paymentStatus !== payStatus) {
          redirecting = true;
          if (payStatus === 'Submitted' && d.paymentStatus === 'Pending') {
            try { sessionStorage.setItem('payRejected', '1'); } catch (e) {}
          }
          location.reload();                                // đổi giữa "chưa chuyển" và "chờ xác nhận"
        }
      })
      .catch(function () {});
  };
  if (statusUrl) { setInterval(poll, 3000); document.addEventListener('visibilitychange', poll); }
})();
