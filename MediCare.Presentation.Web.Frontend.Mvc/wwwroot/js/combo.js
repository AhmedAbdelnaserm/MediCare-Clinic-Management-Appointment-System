/* Searchable dropdowns. Every <select> inside a .filter-bar, .range-picker or GET form (and any
   select marked data-combo-select) becomes a list you can open and also type in to
   narrow down. The native <select> stays in the form, so submit, required and onchange
   keep working, and the page still works with JavaScript off. */
(function () {
    "use strict";

    var uid = 0;

    function clean(text) {
        return (text || "").replace(/\s+/g, " ").trim();
    }

    function enhance(select) {
        if (select.getAttribute("data-combo-ready") || select.multiple || select.hasAttribute("data-native")) {
            return;
        }

        select.setAttribute("data-combo-ready", "1");
        uid += 1;

        var wrap = document.createElement("div");
        wrap.className = "combo combo--select";
        select.parentNode.insertBefore(wrap, select);
        wrap.appendChild(select);

        select.classList.add("combo-native");
        select.tabIndex = -1;
        select.setAttribute("aria-hidden", "true");

        var input = document.createElement("input");
        input.type = "text";
        input.className = (select.className || "").replace("combo-native", "").trim() || "select";
        input.setAttribute("autocomplete", "off");
        input.setAttribute("role", "combobox");
        input.setAttribute("aria-expanded", "false");
        input.setAttribute("aria-autocomplete", "list");
        input.id = (select.id || "combo" + uid) + "_combo";
        input.disabled = select.disabled;

        if (select.id) {
            var label = document.querySelector('label[for="' + select.id + '"]');
            if (label) { label.setAttribute("for", input.id); }
        }

        var caret = document.createElement("span");
        caret.className = "combo-caret";
        caret.setAttribute("aria-hidden", "true");

        var list = document.createElement("div");
        list.className = "combo-list";
        list.setAttribute("role", "listbox");

        wrap.appendChild(input);
        wrap.appendChild(caret);
        wrap.appendChild(list);

        var options = Array.prototype.slice.call(select.options);
        var placeholderOption = options.filter(function (o) { return o.value === ""; })[0];
        input.placeholder = placeholderOption ? clean(placeholderOption.text) : "Select...";

        var items = options.map(function (option) {
            var item = document.createElement("button");
            item.type = "button";
            item.className = "combo-item";
            item.setAttribute("role", "option");
            item.setAttribute("data-value", option.value);
            item.setAttribute("data-name", clean(option.text));
            item.textContent = clean(option.text);
            list.appendChild(item);
            return item;
        });

        var empty = document.createElement("div");
        empty.className = "combo-empty";
        empty.textContent = "No matches";
        empty.hidden = true;
        list.appendChild(empty);

        var active = -1;

        function selectedText() {
            var option = select.options[select.selectedIndex];
            return option && option.value !== "" ? clean(option.text) : "";
        }

        function visible() {
            return items.filter(function (item) { return !item.hidden; });
        }

        function highlight(index) {
            var shown = visible();
            items.forEach(function (item) { item.classList.remove("combo-item--active"); });
            if (shown.length === 0) { active = -1; return; }
            active = Math.max(0, Math.min(index, shown.length - 1));
            shown[active].classList.add("combo-item--active");
            shown[active].scrollIntoView({ block: "nearest" });
        }

        function filter(term) {
            var needle = clean(term).toLowerCase();
            items.forEach(function (item) {
                item.hidden = !!needle && item.getAttribute("data-name").toLowerCase().indexOf(needle) === -1;
            });
            empty.hidden = visible().length !== 0;
        }

        function markSelected() {
            items.forEach(function (item) {
                var on = item.getAttribute("data-value") === select.value;
                item.classList.toggle("combo-item--selected", on);
                item.setAttribute("aria-selected", on ? "true" : "false");
            });
        }

        function open() {
            if (input.disabled) { return; }
            filter("");
            markSelected();
            list.classList.add("combo-list--open");
            input.setAttribute("aria-expanded", "true");
            var selectedIndex = visible().findIndex(function (item) { return item.getAttribute("data-value") === select.value; });
            highlight(selectedIndex < 0 ? 0 : selectedIndex);
        }

        function close() {
            list.classList.remove("combo-list--open");
            input.setAttribute("aria-expanded", "false");
            input.value = selectedText();
        }

        function pick(item) {
            var value = item.getAttribute("data-value");
            var changed = select.value !== value;
            select.value = value;
            input.value = selectedText();
            list.classList.remove("combo-list--open");
            input.setAttribute("aria-expanded", "false");
            if (changed) {
                select.dispatchEvent(new Event("change", { bubbles: true }));
            }
        }

        input.value = selectedText();

        input.addEventListener("focus", function () { input.select(); open(); });
        input.addEventListener("click", function () {
            if (!list.classList.contains("combo-list--open")) { open(); }
        });
        caret.addEventListener("mousedown", function (event) {
            event.preventDefault();
            if (list.classList.contains("combo-list--open")) { close(); input.blur(); } else { input.focus(); }
        });

        input.addEventListener("input", function () {
            filter(input.value);
            list.classList.add("combo-list--open");
            input.setAttribute("aria-expanded", "true");
            highlight(0);
        });

        input.addEventListener("keydown", function (event) {
            var isOpen = list.classList.contains("combo-list--open");

            if (event.key === "ArrowDown") {
                event.preventDefault();
                if (!isOpen) { open(); } else { highlight(active + 1); }
            } else if (event.key === "ArrowUp") {
                event.preventDefault();
                if (!isOpen) { open(); } else { highlight(active - 1); }
            } else if (event.key === "Enter") {
                if (isOpen) {
                    event.preventDefault();
                    var shown = visible();
                    if (shown[active]) { pick(shown[active]); }
                }
            } else if (event.key === "Escape") {
                if (isOpen) { event.preventDefault(); close(); }
            }
        });

        input.addEventListener("blur", function () {
            window.setTimeout(function () {
                if (!list.classList.contains("combo-list--open")) { return; }
                var typed = clean(input.value).toLowerCase();
                var exact = typed && items.filter(function (item) {
                    return item.getAttribute("data-name").toLowerCase() === typed;
                })[0];
                if (exact) { pick(exact); } else { close(); }
            }, 120);
        });

        items.forEach(function (item) {
            item.addEventListener("mousedown", function (event) {
                event.preventDefault();
                pick(item);
            });
        });

        document.addEventListener("mousedown", function (event) {
            if (!wrap.contains(event.target) && list.classList.contains("combo-list--open")) {
                close();
            }
        });

        // Keep the text in step when something else changes the select (form reset).
        select.addEventListener("change", function () { input.value = selectedText(); });
        if (select.form) {
            select.form.addEventListener("reset", function () {
                window.setTimeout(function () { input.value = selectedText(); }, 0);
            });
        }
    }

    function init() {
        document.querySelectorAll(".filter-bar select, .range-picker select, form[method='get'] select, select[data-combo-select]").forEach(enhance);
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init);
    } else {
        init();
    }
})();
