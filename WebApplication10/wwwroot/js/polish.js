(function () {
  'use strict';
  var $ = function (s, c) { return (c || document).querySelector(s); };
  var $$ = function (s, c) { return Array.prototype.slice.call((c || document).querySelectorAll(s)); };
  var reduce = window.matchMedia && matchMedia('(prefers-reduced-motion: reduce)').matches;

  // ---------- Thanh tiến trình cuộn, header, nút lên đầu trang ----------
  var bar = document.createElement('div'); bar.id = 'scrollbar'; document.body.appendChild(bar);
  var top = document.createElement('button');
  top.id = 'totop'; top.type = 'button'; top.setAttribute('aria-label', 'Lên đầu trang');
  top.innerHTML = '<i class="fa fa-angle-up" style="font-size:22px"></i>';
  top.addEventListener('click', function () { window.scrollTo({ top: 0, behavior: reduce ? 'auto' : 'smooth' }); });
  document.body.appendChild(top);
  var header = $('.site-header'), ticking = false;
  var onScroll = function () {
    if (ticking) return; ticking = true;
    requestAnimationFrame(function () {
      var y = window.scrollY || 0, h = document.documentElement.scrollHeight - window.innerHeight;
      bar.style.transform = 'scaleX(' + (h > 0 ? Math.min(1, y / h) : 0) + ')';
      if (header) header.classList.toggle('scrolled', y > 8);
      top.classList.toggle('show', y > 520);
      ticking = false;
    });
  };
  window.addEventListener('scroll', onScroll, { passive: true }); onScroll();

  // ---------- Hiện dần khi cuộn tới ----------
  var targets = '.mcard,.cblock,.coupon,.cinema,.stat,.kpi,.panel,.order,.sec-title,.sec-sub,.page-head,.pos-movie,.stub,.empty';
  var items = $$(targets).filter(function (n) { return !n.closest('.seatscroll') && !n.closest('.dock'); });
  if ('IntersectionObserver' in window && !reduce) {
    var io = new IntersectionObserver(function (es) {
      es.forEach(function (e) {
        if (!e.isIntersecting) return;
        var n = e.target; n.classList.add('in'); io.unobserve(n);
        // Sau khi hiện xong, bỏ lớp để hiệu ứng rê chuột trở lại nhanh như bình thường
        setTimeout(function () { n.classList.remove('rv', 'in'); n.style.removeProperty('--rv'); }, 1300);
      });
    }, { threshold: .08, rootMargin: '0px 0px -40px 0px' });
    items.forEach(function (n) {
      // Thứ tự trễ theo vị trí trong nhóm cùng cha (tối đa 8 bước)
      var idx = 0;
      try {
        var sibs = $$(':scope > ' + n.tagName.toLowerCase() + '.' + n.classList[0], n.parentElement);
        idx = Math.max(0, sibs.indexOf(n));
      } catch (err) {}
      n.style.setProperty('--rv', Math.min(8, idx));
      n.classList.add('rv'); io.observe(n);
    });
  }

  // ---------- Thẻ phim: nghiêng 3D theo con trỏ ----------
  if (!reduce && window.matchMedia('(hover:hover)').matches) {
    $$('.mcard a.cover').forEach(function (c) {
      c.addEventListener('mousemove', function (e) {
        var r = c.getBoundingClientRect(), x = (e.clientX - r.left) / r.width, y = (e.clientY - r.top) / r.height;
        c.style.setProperty('--ry', ((x - .5) * 12).toFixed(2) + 'deg');
        c.style.setProperty('--rx', ((.5 - y) * 12).toFixed(2) + 'deg');
        c.style.setProperty('--mx', (x * 100) + '%'); c.style.setProperty('--my', (y * 100) + '%');
      });
      c.addEventListener('mouseleave', function () { c.style.removeProperty('--rx'); c.style.removeProperty('--ry'); });
    });
    // Poster hero trôi nhẹ theo chuột
    var hero = $('.hero');
    if (hero) hero.addEventListener('mousemove', function (e) {
      var r = hero.getBoundingClientRect(), x = (e.clientX - r.left) / r.width - .5, y = (e.clientY - r.top) / r.height - .5;
      $$('.slide.on .slide-poster', hero).forEach(function (p) {
        p.style.transform = 'rotate(' + (3 + x * 3) + 'deg) translate(' + (x * 14) + 'px,' + (y * 10) + 'px)';
      });
    });
  }

  // ---------- Gợn sóng khi bấm nút ----------
  document.addEventListener('pointerdown', function (e) {
    var b = e.target.closest && e.target.closest('.btn');
    if (!b || reduce || b.classList.contains('is-disabled') || b.disabled) return;
    var r = b.getBoundingClientRect(), d = Math.max(r.width, r.height);
    var s = document.createElement('span'); s.className = 'rip';
    s.style.cssText = 'width:' + d + 'px;height:' + d + 'px;left:' + (e.clientX - r.left - d / 2) + 'px;top:' + (e.clientY - r.top - d / 2) + 'px';
    b.appendChild(s); setTimeout(function () { s.remove(); }, 650);
  });

  // ---------- Chống bấm đúp: nút gửi form chuyển sang trạng thái đang xử lý ----------
  document.addEventListener('submit', function (e) {
    var f = e.target;
    setTimeout(function () {
      if (e.defaultPrevented || !f || f.dataset.noLoading !== undefined) return;
      var btn = f.querySelector('button[type=submit],button:not([type])');
      if (btn && !btn.classList.contains('loading')) { btn.classList.add('loading'); }
    }, 0);
  });
  window.addEventListener('pageshow', function (e) { if (e.persisted) $$('.btn.loading').forEach(function (b) { b.classList.remove('loading'); }); });

  // ---------- Đếm số tăng dần cho thẻ thống kê ----------
  var fmt = function (n) { return n.toLocaleString('vi-VN'); };
  $$('.stat b,.kpi b').forEach(function (b) {
    var txt = b.textContent.trim(), m = /^(\d{1,3}(?:\.\d{3})*|\d+)(\s*đ)?$/.exec(txt);
    if (!m || reduce) return;
    var end = parseInt(m[1].replace(/\./g, ''), 10), suffix = m[2] || '';
    if (!end || end < 2) return;
    var start = null, dur = 1100;
    b.textContent = '0' + suffix;
    var run = function () {
      var step = function (t) {
        if (start === null) start = t;
        var p = Math.min(1, (t - start) / dur), v = Math.round(end * (1 - Math.pow(1 - p, 3)));
        b.textContent = fmt(v) + suffix;
        if (p < 1) requestAnimationFrame(step);
      };
      requestAnimationFrame(step);
    };
    if ('IntersectionObserver' in window) {
      var o = new IntersectionObserver(function (es) { if (es[0].isIntersecting) { o.disconnect(); run(); } }); o.observe(b);
    } else run();
  });

  // ---------- Sơ đồ ghế: làn sóng xuất hiện ----------
  var seatBox = $('.seats');
  if (seatBox && !reduce) {
    $$('.srow', seatBox).forEach(function (row, r) {
      $$('.seat', row).forEach(function (s, c) { s.style.setProperty('--d', r * 2 + c); });
    });
    seatBox.classList.add('wave');
    setTimeout(function () { seatBox.classList.remove('wave'); }, 1800);
  }
  var total = document.getElementById('total');
  if (total && 'MutationObserver' in window) new MutationObserver(function () {
    total.classList.remove('bump'); void total.offsetWidth; total.classList.add('bump');
  }).observe(total, { childList: true, characterData: true, subtree: true });

  // ---------- Pháo giấy khi đặt vé thành công (mỗi đơn một lần) ----------
  var ok = $('.okmark i.fa-check');
  if (ok && !reduce) {
    var key = 'confetti:' + location.pathname + location.search, seen = false;
    try { seen = !!sessionStorage.getItem(key); sessionStorage.setItem(key, '1'); } catch (e) {}
    if (!seen) setTimeout(confetti, 450);
  }
  function confetti() {
    var cv = document.createElement('canvas'); cv.id = 'confetti'; document.body.appendChild(cv);
    var ctx = cv.getContext('2d'), W = cv.width = window.innerWidth, H = cv.height = window.innerHeight;
    var colors = ['#a8141c', '#e0a93b', '#f0c66a', '#1e7a4a', '#fbf4e6', '#c01f29'], ps = [];
    for (var i = 0; i < 140; i++) ps.push({
      x: W / 2 + (Math.random() - .5) * 120, y: H * .32, vx: (Math.random() - .5) * 15, vy: -Math.random() * 14 - 4,
      w: 6 + Math.random() * 7, h: 4 + Math.random() * 6, r: Math.random() * 6, vr: (Math.random() - .5) * .4,
      c: colors[i % colors.length]
    });
    var t0 = performance.now();
    (function frame(t) {
      var age = t - t0; ctx.clearRect(0, 0, W, H);
      ps.forEach(function (p) {
        p.vy += .34; p.vx *= .992; p.x += p.vx; p.y += p.vy; p.r += p.vr;
        ctx.save(); ctx.translate(p.x, p.y); ctx.rotate(p.r);
        ctx.globalAlpha = Math.max(0, 1 - age / 3200); ctx.fillStyle = p.c; ctx.fillRect(-p.w / 2, -p.h / 2, p.w, p.h); ctx.restore();
      });
      if (age < 3200) requestAnimationFrame(frame); else cv.remove();
    })(t0);
  }

  // ---------- Huy hiệu số đơn chờ xác nhận trên thanh công cụ nhân viên ----------
  var pendLink = $('a[data-pending-url]');
  if (pendLink) {
    var badge = pendLink.querySelector('.nbadge');
    var refresh = function () {
      if (document.hidden) return;
      fetch(pendLink.dataset.pendingUrl, { credentials: 'same-origin', headers: { 'Accept': 'application/json' } })
        .then(function (r) { return r.ok ? r.json() : null; })
        .then(function (d) {
          if (!d || !badge) return;
          badge.textContent = d.submitted; badge.classList.toggle('hide', !d.submitted);
        }).catch(function () {});
    };
    refresh(); setInterval(refresh, 8000);
  }
})();
