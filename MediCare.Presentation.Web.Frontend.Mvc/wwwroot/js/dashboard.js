// MediCare dashboards - small progressive enhancements.
// No dependency on any external library.
(function () {
    "use strict";

    // ---- mobile sidebar ----
    var toggle = document.querySelector("[data-sidebar-toggle]");

    if (toggle) {
        toggle.addEventListener("click", function () {
            document.body.classList.toggle("sidebar-open");
        });
    }

    document.addEventListener("click", function (event) {
        if (!document.body.classList.contains("sidebar-open")) {
            return;
        }

        var sidebar = document.getElementById("dashSidebar");

        if (sidebar && !sidebar.contains(event.target) && !toggle.contains(event.target)) {
            document.body.classList.remove("sidebar-open");
        }
    });

    // ---- tables on phones: each cell gets its column title (see .dash-table in dashboard.css) ----
    document.querySelectorAll(".dash-table").forEach(function (table) {
        var heads = Array.prototype.map.call(
            table.querySelectorAll("thead th"),
            function (th) { return th.textContent.trim(); });

        table.querySelectorAll("tbody tr").forEach(function (row) {
            Array.prototype.forEach.call(row.children, function (cell, index) {
                if (heads[index]) {
                    cell.setAttribute("data-label", heads[index]);
                }
            });
        });
    });

    // ---- quick filter on the current dashboard ----
    var search = document.querySelector("[data-dash-search]");

    if (!search) {
        return;
    }

    var rows = Array.prototype.slice.call(
        document.querySelectorAll(".dash-content [data-searchable]"));

    // Nothing on this page to filter: hide the box instead of leaving a dead control.
    if (!rows.length) {
        var box = search.closest(".search-box");
        if (box) { box.style.display = "none"; }
        return;
    }

    search.placeholder = "Filter this page...";

    search.addEventListener("input", function () {
        var term = search.value.trim().toLowerCase();

        rows.forEach(function (row) {
            var text = (row.getAttribute("data-searchable") || "").toLowerCase();
            row.style.display = !term || text.indexOf(term) !== -1 ? "" : "none";
        });
    });
})();

    // ---- combobox: typeable input with a suggestion dropdown ----
    document.querySelectorAll("[data-combo]").forEach(function (combo) {
        var input = combo.querySelector("[data-combo-input]");
        var value = combo.querySelector("[data-combo-value]");
        var list = combo.querySelector("[data-combo-list]");

        if (!input || !value || !list) {
            return;
        }

        var items = Array.prototype.slice.call(list.querySelectorAll(".combo-item"));

        function open() {
            list.classList.add("combo-list--open");
            filter("");
        }

        function close() {
            list.classList.remove("combo-list--open");
        }

        function filter(term) {
            var needle = term.trim().toLowerCase();

            items.forEach(function (item) {
                var name = (item.getAttribute("data-name") || "").toLowerCase();
                item.style.display = !needle || name.indexOf(needle) !== -1 ? "" : "none";
            });
        }

        input.addEventListener("focus", open);
        input.addEventListener("input", function () {
            value.value = "";
            filter(input.value);
            list.classList.add("combo-list--open");
        });

        items.forEach(function (item) {
            item.addEventListener("mousedown", function (event) {
                event.preventDefault();
                value.value = item.getAttribute("data-id") || "";
                input.value = item.getAttribute("data-name") || "";
                close();
            });
        });

        input.addEventListener("blur", function () {
            window.setTimeout(close, 120);
        });

        document.addEventListener("click", function (event) {
            if (!combo.contains(event.target)) {
                close();
            }
        });
    });
