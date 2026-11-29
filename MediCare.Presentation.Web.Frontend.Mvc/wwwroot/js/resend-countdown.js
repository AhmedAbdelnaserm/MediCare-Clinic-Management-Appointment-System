(function () {
    var button = document.querySelector('[data-resend-seconds]');

    if (!button) {
        return;
    }

    var left = parseInt(button.getAttribute('data-resend-seconds'), 10) || 0;

    if (left <= 0) {
        return;
    }

    var label = function () {
        button.textContent = left > 0 ? 'Resend code (wait ' + left + 's)' : 'Resend code';
    };

    button.disabled = true;
    label();

    var timer = setInterval(function () {
        left -= 1;

        if (left <= 0) {
            clearInterval(timer);
            button.disabled = false;
        }

        label();
    }, 1000);
})();
