(function () {
  'use strict';
  var app = document.getElementById('seatapp');
  if (!app) return;

  var api = app.dataset.api;                 // /api/v1/showtimes/{id}/seats
  var max = +app.dataset.max;
  var tokenInput = app.querySelector('input[name="__RequestVerificationToken"]');
  var token = tokenInput ? tokenInput.value : '';
  var buttons = Array.prototype.slice.call(app.querySelectorAll('.seats .seat'));
  var byId = {};
  buttons.forEach(function (b) { byId[b.dataset.id] = b; });

  var picked = document.getElementById('picked'), totalEl = document.getElementById('total');
  var go = document.getElementById('go'), timerBox = document.getElementById('timer'), clock = document.getElementById('clock');
  var clearBtn = document.getElementById('clear');
  var busy = false, left = app.dataset.seconds === '' ? null : +app.dataset.seconds, wasHolding = left !== null;

  var fmt = function (n) { return n.toLocaleString('vi-VN') + ' đ'; };

  function toast(msg, ok) {
    var box = document.querySelector('.toasts');
    if (!box) return;
    var t = document.createElement('div');
    t.className = 'toast ' + (ok ? 'ok' : 'bad');
    var i = document.createElement('i'); i.className = 'fa ' + (ok ? 'fa-check-circle' : 'fa-exclamation-circle');
    var s = document.createElement('span'); s.textContent = msg;
    t.appendChild(i); t.appendChild(s); box.appendChild(t);
    setTimeout(function () { t.classList.add('leave'); setTimeout(function () { t.remove(); }, 320); }, 5000);
  }

  function request(method, url) {
    return fetch(url, { method: method, credentials: 'same-origin', headers: { 'RequestVerificationToken': token, 'Accept': 'application/json' } })
      .then(function (r) {
        if (r.status === 401) { location.href = '/Account/Login?returnUrl=' + encodeURIComponent(location.pathname + location.search); throw new Error('auth'); }
        return r.json().catch(function () { return {}; }).then(function (d) { return { status: r.status, data: d }; });
      });
  }

  // Áp trạng thái ghế do máy chủ trả về lên sơ đồ
  function apply(snap) {
    var booked = {}, held = {}, mine = {};
    snap.booked.forEach(function (id) { booked[id] = 1; });
    snap.held.forEach(function (id) { held[id] = 1; });
    snap.mine.forEach(function (id) { mine[id] = 1; });
    buttons.forEach(function (b) {
      var id = b.dataset.id;
      var isTaken = !!booked[id], isHeld = !isTaken && !!held[id], isMine = !isTaken && !isHeld && !!mine[id];
      b.classList.toggle('taken', isTaken);
      b.classList.toggle('held', isHeld);
      b.classList.toggle('sel', isMine);
      b.disabled = isTaken || isHeld;
      b.setAttribute('aria-pressed', isMine ? 'true' : 'false');
    });
    left = (typeof snap.secondsLeft === 'number') ? snap.secondsLeft : null;
    if (wasHolding && left === null && snap.mine.length === 0 && expiredFlag) {
      toast('Hết thời gian giữ ghế. Vui lòng chọn lại ghế.', false);
    }
    wasHolding = left !== null;
    render();
  }

  var expiredFlag = false;

  function render() {
    var names = [], total = 0, ids = [];
    buttons.forEach(function (b) {
      if (b.classList.contains('sel')) { names.push(b.dataset.name); total += +b.dataset.price; ids.push(b.dataset.id); }
    });
    picked.innerHTML = '';
    if (!names.length) {
      var s = document.createElement('span'); s.className = 'muted';
      s.textContent = 'Chưa chọn ghế nào. Tối đa ' + max + ' ghế mỗi lần.'; picked.appendChild(s);
    }
    names.forEach(function (n) { var t = document.createElement('span'); t.className = 'tag'; t.textContent = n; picked.appendChild(t); });
    totalEl.textContent = fmt(total);
    var any = ids.length > 0;
    go.classList.toggle('is-disabled', !any);
    go.setAttribute('aria-disabled', any ? 'false' : 'true');
    if (clearBtn) clearBtn.classList.toggle('hide', !any);
    timerBox.classList.toggle('hide', left === null || !any);
    tickDisplay();
  }

  function tickDisplay() {
    if (left === null) return;
    var m = Math.floor(left / 60), s = left % 60;
    clock.textContent = (m < 10 ? '0' : '') + m + ':' + (s < 10 ? '0' : '') + s;
    timerBox.classList.toggle('urgent', left <= 60);
  }

  function refresh() {
    if (busy) return Promise.resolve();
    return fetch(api, { credentials: 'same-origin', headers: { 'Accept': 'application/json' } })
      .then(function (r) { if (r.status === 401) { location.reload(); throw new Error('auth'); } return r.json(); })
      .then(apply)
      .catch(function () { /* mạng chập chờn: lần hỏi sau sẽ tự cập nhật */ });
  }

  buttons.forEach(function (b) {
    b.addEventListener('click', function () {
      if (busy || b.disabled) return;
      var id = b.dataset.id, selected = b.classList.contains('sel');
      if (!selected && app.querySelectorAll('.seats .seat.sel').length >= max) {
        toast('Bạn chỉ được chọn tối đa ' + max + ' ghế mỗi lần.', false); return;
      }
      busy = true; b.disabled = true;
      request(selected ? 'DELETE' : 'POST', api + '/' + id + '/lock')
        .then(function (res) {
          if (res.status >= 400) toast(res.data.message || 'Không thể chọn ghế này.', false);
        })
        .catch(function () { toast('Mất kết nối, vui lòng thử lại.', false); })
        .then(function () { busy = false; return refresh(); });
    });
  });

  if (clearBtn) clearBtn.addEventListener('click', function () {
    if (busy) return;
    busy = true;
    request('DELETE', api).catch(function () {}).then(function () { busy = false; return refresh(); });
  });

  // Đếm ngược từng giây; hết giờ thì hỏi lại máy chủ (máy chủ mới là nơi quyết định ghế còn giữ hay không)
  setInterval(function () {
    if (left === null) return;
    if (left > 0) { left--; tickDisplay(); }
    if (left <= 0) { expiredFlag = true; refresh(); }
  }, 1000);

  // Cập nhật ghế người khác chọn/nhả gần như theo thời gian thực
  setInterval(refresh, 4000);
  document.addEventListener('visibilitychange', function () { if (!document.hidden) refresh(); });

  render();
})();
