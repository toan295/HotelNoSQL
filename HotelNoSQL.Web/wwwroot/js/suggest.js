// Gợi ý loại phòng khi gõ (combobox + listbox). JS thuần, debounce 250ms, tối đa 8 gợi ý, lỗi mạng thì im lặng.
(function () {
    var input = document.getElementById('tuKhoa');
    var list = document.getElementById('goiYList');
    if (!input || !list) return;

    var timer = null, controller = null, items = [], active = -1;

    function dong() {
        list.hidden = true;
        list.innerHTML = '';
        items = [];
        active = -1;
        input.setAttribute('aria-expanded', 'false');
        input.removeAttribute('aria-activedescendant');
    }

    function chon(i) {
        var it = items[i];
        if (!it) return;
        input.value = it.ten;       // điền ô tìm kiếm; người dùng bấm "Tìm kiếm" để lọc
        dong();
        input.focus();
    }

    function danhDau(i) {
        var lis = list.children;
        for (var k = 0; k < lis.length; k++) {
            var on = k === i;
            lis[k].classList.toggle('active', on);
            lis[k].setAttribute('aria-selected', on ? 'true' : 'false');
        }
        active = i;
        if (i >= 0) input.setAttribute('aria-activedescendant', lis[i].id); else input.removeAttribute('aria-activedescendant');
    }

    function hien(ds) {
        list.innerHTML = '';
        items = ds.slice(0, 8);
        if (!items.length) { dong(); return; }
        items.forEach(function (it, i) {
            var li = document.createElement('li');
            li.id = 'goiY' + i;
            li.setAttribute('role', 'option');
            li.setAttribute('aria-selected', 'false');
            li.textContent = it.ten;                  // textContent: không chèn HTML
            li.addEventListener('mousedown', function (e) { e.preventDefault(); chon(i); });
            list.appendChild(li);
        });
        list.hidden = false;
        input.setAttribute('aria-expanded', 'true');
        active = -1;
    }

    function tai() {
        var q = input.value.trim();
        if (q.length < 2) { dong(); return; }
        if (controller) controller.abort();
        controller = window.AbortController ? new AbortController() : null;
        fetch('/Home/Suggest?q=' + encodeURIComponent(q.slice(0, 50)), controller ? { signal: controller.signal } : {})
            .then(function (r) { return r.ok ? r.json() : []; })
            .then(function (ds) { if (Array.isArray(ds) && input.value.trim() === q) hien(ds); })
            .catch(function () { /* lỗi mạng: im lặng */ });
    }

    input.addEventListener('input', function () {
        clearTimeout(timer);
        timer = setTimeout(tai, 250);
    });

    input.addEventListener('keydown', function (e) {
        if (list.hidden || !items.length) return;
        if (e.key === 'ArrowDown') { e.preventDefault(); danhDau((active + 1) % items.length); }
        else if (e.key === 'ArrowUp') { e.preventDefault(); danhDau((active - 1 + items.length) % items.length); }
        else if (e.key === 'Enter' && active >= 0) { e.preventDefault(); chon(active); }
        else if (e.key === 'Escape') { dong(); }
    });

    input.addEventListener('blur', function () { setTimeout(dong, 120); });
})();
