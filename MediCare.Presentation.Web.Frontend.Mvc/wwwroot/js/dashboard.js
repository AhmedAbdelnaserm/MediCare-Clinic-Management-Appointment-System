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

    // ---- quick filter on the current dashboard ----
    var search = document.querySelector("[data-dash-search]");

    if (!search) {
        return;
    }

    var rows = Array.prototype.slice.call(
        document.querySelectorAll(".dash-content [data-searchable]"));

    if (!rows.length) {
        return;
    }

    search.addEventListener("input", function () {
        var term = search.value.trim().toLowerCase();

        rows.forEach(function (row) {
            var text = (row.getAttribute("data-searchable") || "").toLowerCase();
            row.style.display = !term || text.indexOf(term) !== -1 ? "" : "none";
        });
    });
})();
