/* Searchable dropdowns. Every <select> inside a .filter-bar, .range-picker or GET form (and any
   select marked data-combo-select) becomes a button that opens a list with its own search box.
   The native <select> stays in the form, so submit, required and onchange keep working, and
   the page still works with JavaScript off.

   Options for a dependent select:
     data-depends-on="parentSelectId"   the select this one depends on
     data-depends-placeholder="text"    shown while the parent has no value (the select is disabled)
     <option data-parent="12">          option belongs to the parent option whose value is 12
   Other switches: data-no-search hides the search box, data-native leaves the select alone. */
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

        var parentId = select.getAttribute("data-depends-on");
        var parent = parentId ? document.getElementById(parentId) : null;
        var dependsPlaceholder = select.getAttribute("data-depends-placeholder") || "Select first";
        var withSearch = !select.hasAttribute("data-no-search");

        var wrap = document.createElement("div");
        wrap.className = "combo combo--select";
        select.parentNode.insertBefore(wrap, select);
        wrap.appendChild(select);

        select.classList.add("combo-native");
        select.tabIndex = -1;
        select.setAttribute("aria-hidden", "true");

        var display = document.createElement("input");
        display.type = "text";
        display.readOnly = true;
        display.className = (select.className || "").replace("combo-native", "").trim() || "select";
        display.classList.add("combo-display");
        display.setAttribute("autocomplete", "off");
        display.setAttribute("role", "combobox");
        display.setAttribute("aria-haspopup", "listbox");
        display.setAttribute("aria-expanded", "false");
        display.id = (select.id || "combo" + uid) + "_combo";

        if (select.id) {
            var label = document.querySelector('label[for="' + select.id + '"]');
            if (label) { label.setAttribute("for", display.id); }
        }

        var caret = document.createElement("span");
        caret.className = "combo-caret";
        caret.setAttribute("aria-hidden", "true");

        var list = document.createElement("div");
        list.className = "combo-list";

        var search = document.createElement("input");
        search.type = "text";
        search.className = "combo-search";
        search.placeholder = "Search...";
        search.setAttribute("autocomplete", "off");
        search.setAttribute("aria-label", "Search options");

        var scroller = document.createElement("div");
        scroller.className = "combo-options";
        scroller.setAttribute("role", "listbox");

        if (withSearch) {
            var searchRow = document.createElement("div");
            searchRow.className = "combo-search-row";
            searchRow.appendChild(search);
            list.appendChild(searchRow);
        }
        list.appendChild(scroller);

        wrap.appendChild(display);
        wrap.appendChild(caret);
        wrap.appendChild(list);

        var options = Array.prototype.slice.call(select.options);
        var placeholderOption = options.filter(function (o) { return o.value === ""; })[0];
        var placeholderText = placeholderOption ? clean(placeholderOption.text) : "Select...";

        var items = options.map(function (option) {
            var item = document.createElement("button");
            item.type = "button";
            item.className = "combo-item";
            item.setAttribute("role", "option");
            item.setAttribute("data-value", option.value);
            item.setAttribute("data-name", clean(option.text));
            var optionParent = option.getAttribute("data-parent");
            if (optionParent !== null) { item.setAttribute("data-parent", optionParent); }
            item.textContent = clean(option.text);
            scroller.appendChild(item);
            return item;
        });

        var empty = document.createElement("div");
        empty.className = "combo-empty";
        empty.textContent = "No matches";
        empty.hidden = true;
        scroller.appendChild(empty);

        var active = -1;

        function parentValue() { return parent ? parent.value : ""; }

        function allowed(item) {
            if (!parent) { return true; }
            if (item.getAttribute("data-value") === "") { return true; }
            return item.getAttribute("data-parent") === parentValue();
        }

        function selectedText() {
            var option = select.options[select.selectedIndex];
            return option && option.value !== "" ? clean(option.text) : "";
        }

        function paint() {
            var blocked = !!parent && parentValue() === "";
            select.disabled = blocked || select.hasAttribute("data-force-disabled");
            display.disabled = select.disabled;
            display.value = selectedText();
            display.placeholder = blocked ? dependsPlaceholder : placeholderText;
            wrap.classList.toggle("combo--disabled", display.disabled);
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
                var matches = !needle || item.getAttribute("data-name").toLowerCase().indexOf(needle) !== -1;
                item.hidden = !(allowed(item) && matches);
            });
            empty.hidden = items.some(function (item) { return !item.hidden; });
        }

        function markSelected() {
            items.forEach(function (item) {
                var on = item.getAttribute("data-value") === select.value;
                item.classList.toggle("combo-item--selected", on);
                item.setAttribute("aria-selected", on ? "true" : "false");
            });
        }

        function isOpen() { return list.classList.contains("combo-list--open"); }

        function open() {
            if (display.disabled || isOpen()) { return; }
            search.value = "";
            filter("");
            markSelected();
            list.classList.add("combo-list--open");
            display.setAttribute("aria-expanded", "true");
            var shown = visible();
            var selectedIndex = shown.findIndex(function (item) { return item.getAttribute("data-value") === select.value; });
            highlight(selectedIndex < 0 ? 0 : selectedIndex);
            if (withSearch) { search.focus(); }
        }

        function close(returnFocus) {
            if (!isOpen()) { return; }
            list.classList.remove("combo-list--open");
            display.setAttribute("aria-expanded", "false");
            if (returnFocus) { display.focus(); }
        }

        function pick(item) {
            var value = item.getAttribute("data-value");
            var changed = select.value !== value;
            select.value = value;
            display.value = selectedText();
            close(true);
            if (changed) {
                select.dispatchEvent(new Event("change", { bubbles: true }));
            }
        }

        function onKey(event) {
            if (event.key === "ArrowDown") {
                event.preventDefault();
                if (!isOpen()) { open(); } else { highlight(active + 1); }
            } else if (event.key === "ArrowUp") {
                event.preventDefault();
                if (!isOpen()) { open(); } else { highlight(active - 1); }
            } else if (event.key === "Enter") {
                if (isOpen()) {
                    event.preventDefault();
                    var shown = visible();
                    if (shown[active]) { pick(shown[active]); }
                } else if (event.target === display) {
                    event.preventDefault();
                    open();
                }
            } else if (event.key === " " && event.target === display) {
                event.preventDefault();
                open();
            } else if (event.key === "Escape") {
                if (isOpen()) { event.preventDefault(); close(true); }
            } else if (event.key === "Tab") {
                close(false);
            }
        }

        display.addEventListener("mousedown", function (event) {
            event.preventDefault();
            if (isOpen()) { close(false); } else { display.focus(); open(); }
        });
        caret.addEventListener("mousedown", function (event) {
            event.preventDefault();
            if (isOpen()) { close(false); } else { display.focus(); open(); }
        });
        display.addEventListener("keydown", onKey);
        search.addEventListener("keydown", onKey);

        search.addEventListener("input", function () {
            filter(search.value);
            highlight(0);
        });

        items.forEach(function (item) {
            item.addEventListener("mousedown", function (event) {
                event.preventDefault();
                pick(item);
            });
        });

        document.addEventListener("mousedown", function (event) {
            if (!wrap.contains(event.target)) { close(false); }
        });

        wrap.addEventListener("focusout", function (event) {
            if (event.relatedTarget && !wrap.contains(event.relatedTarget)) { close(false); }
        });

        // Keep the text in step when something else changes the select (form reset).
        select.addEventListener("change", function () { display.value = selectedText(); });
        if (select.form) {
            select.form.addEventListener("reset", function () {
                window.setTimeout(function () { paint(); }, 0);
            });
        }

        if (parent) {
            parent.addEventListener("change", function () {
                var current = select.options[select.selectedIndex];
                var stillValid = current && (current.value === "" || current.getAttribute("data-parent") === parentValue());
                if (!stillValid) { select.value = ""; }
                paint();
            });
        }

        paint();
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
