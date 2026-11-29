(function () {
    var bell = document.querySelector('[data-notif]');

    if (!bell) {
        return;
    }

    var panel = bell.querySelector('[data-notif-panel]');
    var list = bell.querySelector('[data-notif-list]');
    var dot = bell.querySelector('[data-notif-dot]');
    var toggle = bell.querySelector('[data-notif-toggle]');
    var markAll = bell.querySelector('[data-notif-markall]');
    var loaded = false;
    var unread = 0;

    function esc(value) {
        var holder = document.createElement('div');
        holder.textContent = value == null ? '' : value;
        return holder.innerHTML;
    }

    function token() {
        var input = bell.querySelector('input[name="__RequestVerificationToken"]');
        return input ? input.value : '';
    }

    function post(action, body) {
        var payload = new URLSearchParams(body || {});
        payload.append('__RequestVerificationToken', token());

        return fetch('/Notifications/' + action, {
            method: 'POST',
            credentials: 'same-origin',
            headers: {
                'Content-Type': 'application/x-www-form-urlencoded; charset=UTF-8',
                'RequestVerificationToken': token(),
                Accept: 'application/json'
            },
            body: payload.toString()
        }).then(function (response) { return response.json(); });
    }

    function paintCount() {
        dot.hidden = unread <= 0;

        if (markAll) {
            markAll.hidden = unread <= 0;
            markAll.textContent = 'Mark all read';
        }
    }

    function render(items) {
        if (!items || items.length === 0) {
            list.innerHTML = '<div class="notif-empty">Nothing new right now.</div>';
            return;
        }

        list.innerHTML = items.map(function (item) {
            var href = item.url ? esc(item.url) : '#';
            var read = item.read ? ' notif-item--read' : '';
            return '<a class="notif-item notif-item--' + esc(item.tone) + read + '" href="' + href + '"' +
                ' data-notif-id="' + esc(item.id) + '" data-notif-read="' + (item.read ? '1' : '0') + '">' +
                '<span class="notif-item-title">' + esc(item.title) + '</span>' +
                '<span class="notif-item-body">' + esc(item.body) + '</span>' +
                '<span class="notif-item-time">' + esc(item.at) + '</span>' +
                '</a>';
        }).join('');
    }

    function load() {
        if (loaded) {
            return;
        }

        loaded = true;

        fetch('/Notifications/Summary', { headers: { Accept: 'application/json' }, credentials: 'same-origin' })
            .then(function (response) { return response.json(); })
            .then(function (data) {
                unread = data.count || 0;
                render(data.items || []);
                paintCount();
            })
            .catch(function () {
                loaded = false;
                list.innerHTML = '<div class="notif-empty">Could not load notifications.</div>';
            });
    }

    list.addEventListener('click', function (event) {
        var item = event.target.closest('[data-notif-id]');

        if (!item) {
            return;
        }

        if (item.getAttribute('data-notif-read') === '1') {
            return;
        }

        // Mark it read and let the browser follow the link.
        event.preventDefault();
        item.classList.add('is-busy');

        post('MarkRead', { id: item.getAttribute('data-notif-id') })
            .then(function (result) {
                item.classList.remove('is-busy');

                if (result && result.ok) {
                    item.classList.add('notif-item--read');
                    item.setAttribute('data-notif-read', '1');
                    unread = Math.max(0, unread - 1);
                    paintCount();
                }

                var href = item.getAttribute('href');

                if (href && href !== '#') {
                    window.location.href = href;
                }
            })
            .catch(function () {
                item.classList.remove('is-busy');
                var href = item.getAttribute('href');

                if (href && href !== '#') {
                    window.location.href = href;
                }
            });
    });

    if (markAll) {
        markAll.addEventListener('click', function (event) {
            event.stopPropagation();
            markAll.disabled = true;

            post('MarkAllRead')
                .then(function (result) {
                    markAll.disabled = false;

                    if (result && result.ok) {
                        unread = 0;
                        Array.prototype.forEach.call(list.querySelectorAll('[data-notif-id]'), function (item) {
                            item.classList.add('notif-item--read');
                            item.setAttribute('data-notif-read', '1');
                        });
                        paintCount();
                    }
                })
                .catch(function () {
                    markAll.disabled = false;
                });
        });
    }

    toggle.addEventListener('click', function (event) {
        event.stopPropagation();
        panel.hidden = !panel.hidden;

        if (!panel.hidden) {
            load();
        }
    });

    document.addEventListener('click', function (event) {
        if (!bell.contains(event.target)) {
            panel.hidden = true;
        }
    });

    if (location.hash === '#notifications') {
        panel.hidden = false;
    }

    load();
})();
