// MediCare dashboards - small progressive enhancements.
// No dependency on any external library.
(function () {
    "use strict";

    // ---- compact, auto-dismissing success toast ----
    document.querySelectorAll(".dash-content .card.notice").forEach(function (notice) {
        if (!notice.querySelector(".stat-icon--green")) { return; }

        notice.classList.add("notice--toast");
        notice.setAttribute("role", "status");
        notice.setAttribute("aria-live", "polite");

        var close = document.createElement("button");
        close.type = "button";
        close.className = "notice--toast-close";
        close.setAttribute("aria-label", "Dismiss message");
        close.textContent = "×";
        notice.appendChild(close);

        var dismissTimer;
        function dismiss() {
            window.clearTimeout(dismissTimer);
            notice.classList.add("is-leaving");
            window.setTimeout(function () { notice.remove(); }, 220);
        }

        close.addEventListener("click", dismiss);
        dismissTimer = window.setTimeout(dismiss, 5000);
    });

    // ---- mobile sidebar ----
    var toggle = document.querySelector("[data-sidebar-toggle]");

    if (toggle) {
        toggle.addEventListener("click", function () {
            document.body.classList.toggle("sidebar-open");
        });
    }

    // ---- profile side panel ----
    var profileToggle = document.querySelector("[data-profile-toggle]");
    var profileDrawer = document.getElementById("profileDrawer");
    var profileClosers = document.querySelectorAll("[data-profile-close]");
    var clinicEditor = document.getElementById("clinicProfileEditor");
    var clinicEditorLoaded = false;
    var doctorEditor = document.getElementById("doctorProfileEditor");
    var doctorEditorLoaded = false;
    var patientEditor = document.getElementById("patientProfileEditor");
    var patientEditorLoaded = false;

    function showEditorErrors(host, messages) {
        var errorBox = host.querySelector("[data-editor-errors]");
        if (!errorBox) { return; }
        errorBox.textContent = messages.join(" ");
        errorBox.hidden = messages.length === 0;
    }

    function initializeClinicEditor(host) {
        var form = host.querySelector("[data-clinic-editor-form]");
        if (!form) { return; }

        var city = form.querySelector("[data-areas-url]");
        var area = form.querySelector("[name='AreaId']");
        var currentArea = area ? area.value : "";

        if (city && area) {
            city.addEventListener("change", function () {
                var cityId = city.value;
                area.innerHTML = '<option value="">Select an area</option>';
                if (!cityId) { return; }

                var url = city.getAttribute("data-areas-url") + "?cityId=" + encodeURIComponent(cityId);
                fetch(url, { credentials: "same-origin" })
                    .then(function (response) { return response.ok ? response.json() : []; })
                    .then(function (items) {
                        items.forEach(function (item) {
                            var option = document.createElement("option");
                            option.value = item.id;
                            option.textContent = item.name;
                            if (String(item.id) === currentArea) { option.selected = true; }
                            area.appendChild(option);
                        });
                        currentArea = "";
                    })
                    .catch(function () { showEditorErrors(host, ["Areas could not be loaded. Please try again."]); });
            });
        }

        form.addEventListener("submit", function (event) {
            event.preventDefault();
            showEditorErrors(host, []);
            var message = form.querySelector("[data-editor-message]");
            var saveButton = form.querySelector("[data-editor-save]");
            if (message) { message.hidden = true; }
            saveButton.disabled = true;
            saveButton.setAttribute("aria-busy", "true");

            fetch(form.action, {
                method: "POST",
                body: new FormData(form),
                credentials: "same-origin"
            }).then(function (response) {
                return response.json().catch(function () { return {}; }).then(function (payload) {
                    if (!response.ok) {
                        var errors = payload.errors || {};
                        var messages = Object.keys(errors).reduce(function (all, key) {
                            return all.concat(errors[key]);
                        }, []);
                        throw new Error(messages.join(" ") || "Clinic details could not be saved.");
                    }
                    return payload;
                });
            }).then(function () {
                if (message) {
                    message.textContent = "Clinic details saved. Refreshing…";
                    message.hidden = false;
                }
                window.setTimeout(function () { window.location.reload(); }, 650);
            }).catch(function (error) {
                showEditorErrors(host, [error.message || "Clinic details could not be saved."]);
                saveButton.disabled = false;
                saveButton.removeAttribute("aria-busy");
            });
        });
    }

    function loadClinicEditor() {
        if (!clinicEditor || clinicEditorLoaded) { return; }
        fetch(clinicEditor.getAttribute("data-editor-url"), { credentials: "same-origin" })
            .then(function (response) {
                if (!response.ok) { throw new Error("Clinic details could not be loaded."); }
                return response.text();
            })
            .then(function (html) {
                clinicEditor.innerHTML = html;
                clinicEditorLoaded = true;
                initializeClinicEditor(clinicEditor);
            })
            .catch(function (error) {
                clinicEditor.innerHTML = '<div class="profile-editor-message profile-editor-message--error"></div>';
                clinicEditor.firstElementChild.textContent = error.message;
            });
    }

    function initializeDoctorEditor(host) {
        host.querySelectorAll("[data-profile-ajax-form]").forEach(function (form) {
            form.addEventListener("submit", function (event) {
                event.preventDefault();
                var successBox = form.querySelector("[data-form-message]");
                var errorBox = form.querySelector("[data-form-error]");
                var submit = form.querySelector("[type='submit']");
                if (successBox) { successBox.hidden = true; }
                if (errorBox) { errorBox.hidden = true; }
                submit.disabled = true;

                fetch(form.action, {
                    method: "POST",
                    body: new FormData(form),
                    credentials: "same-origin",
                    headers: { "X-Requested-With": "XMLHttpRequest" }
                }).then(function (response) {
                    return response.json().catch(function () { return {}; }).then(function (payload) {
                        if (!response.ok) { throw new Error(payload.message || "Your profile could not be updated."); }
                        return payload;
                    });
                }).then(function (payload) {
                    if (successBox) {
                        successBox.textContent = payload.message || "Saved successfully.";
                        successBox.hidden = false;
                    }
                    window.setTimeout(function () { window.location.reload(); }, 650);
                }).catch(function (error) {
                    if (errorBox) {
                        errorBox.textContent = error.message || "Your profile could not be updated.";
                        errorBox.hidden = false;
                    }
                    submit.disabled = false;
                });
            });
        });

        var bio = host.querySelector("#DoctorPanelBio");
        var count = host.querySelector("[data-bio-count]");
        if (bio && count) {
            bio.addEventListener("input", function () { count.textContent = bio.value.length; });
        }

        var photoInput = host.querySelector("#DoctorPanelPhoto");
        var photoPreview = host.querySelector("[data-photo-preview]");
        var removePhoto = host.querySelector("[data-remove-photo]");
        if (photoInput && photoPreview) {
            photoInput.addEventListener("change", function () {
                var file = photoInput.files && photoInput.files[0];
                if (!file) { return; }
                photoPreview.src = URL.createObjectURL(file);
                photoPreview.hidden = false;
                if (removePhoto) { removePhoto.checked = false; }
            });
        }
        if (removePhoto) {
            removePhoto.addEventListener("change", function () {
                if (removePhoto.checked) {
                    if (photoInput) { photoInput.value = ""; }
                    photoPreview.hidden = true;
                }
            });
        }
    }

    function loadDoctorEditor() {
        if (!doctorEditor || doctorEditorLoaded) { return; }
        fetch(doctorEditor.getAttribute("data-editor-url"), { credentials: "same-origin" })
            .then(function (response) {
                if (!response.ok) { throw new Error("Your profile could not be loaded."); }
                return response.text();
            })
            .then(function (html) {
                doctorEditor.innerHTML = html;
                doctorEditorLoaded = true;
                initializeDoctorEditor(doctorEditor);
            })
            .catch(function (error) {
                doctorEditor.innerHTML = '<div class="profile-editor-message profile-editor-message--error"></div>';
                doctorEditor.firstElementChild.textContent = error.message;
            });
    }

    function initializePatientEditor(host) {
        var form = host.querySelector("[data-patient-editor-form]");
        if (!form) { return; }

        form.addEventListener("submit", function (event) {
            event.preventDefault();
            var successBox = form.querySelector("[data-patient-editor-success]");
            var errorBox = form.querySelector("[data-patient-editor-error]");
            var submit = form.querySelector("[data-patient-editor-save]");
            if (successBox) { successBox.hidden = true; }
            if (errorBox) { errorBox.hidden = true; }
            submit.disabled = true;
            submit.setAttribute("aria-busy", "true");

            fetch(form.action, {
                method: "POST",
                body: new FormData(form),
                credentials: "same-origin",
                headers: { "X-Requested-With": "XMLHttpRequest" }
            }).then(function (response) {
                return response.json().catch(function () { return {}; }).then(function (payload) {
                    if (!response.ok) { throw new Error(payload.message || "Your profile could not be updated."); }
                    return payload;
                });
            }).then(function (payload) {
                if (successBox) {
                    successBox.textContent = payload.message || "Your profile was updated.";
                    successBox.hidden = false;
                }
                window.setTimeout(function () { window.location.reload(); }, 650);
            }).catch(function (error) {
                if (errorBox) {
                    errorBox.textContent = error.message || "Your profile could not be updated.";
                    errorBox.hidden = false;
                }
                submit.disabled = false;
                submit.removeAttribute("aria-busy");
            });
        });
    }

    function loadPatientEditor() {
        if (!patientEditor || patientEditorLoaded) { return; }
        fetch(patientEditor.getAttribute("data-editor-url"), { credentials: "same-origin" })
            .then(function (response) {
                if (!response.ok) { throw new Error("Your profile could not be loaded."); }
                return response.text();
            })
            .then(function (html) {
                patientEditor.innerHTML = html;
                patientEditorLoaded = true;
                initializePatientEditor(patientEditor);
            })
            .catch(function (error) {
                patientEditor.innerHTML = '<div class="profile-editor-message profile-editor-message--error"></div>';
                patientEditor.firstElementChild.textContent = error.message;
            });
    }

    function closeProfile() {
        document.body.classList.remove("profile-open");
        if (profileDrawer) { profileDrawer.setAttribute("aria-hidden", "true"); }
    }

    if (profileToggle && profileDrawer) {
        profileToggle.addEventListener("click", function () {
            document.body.classList.add("profile-open");
            profileDrawer.setAttribute("aria-hidden", "false");
            loadClinicEditor();
            loadDoctorEditor();
            loadPatientEditor();
        });
        profileClosers.forEach(function (button) { button.addEventListener("click", closeProfile); });
        document.addEventListener("keydown", function (event) { if (event.key === "Escape") { closeProfile(); } });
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

    // Let action menus escape the table's horizontal scroll viewport while open.
    document.querySelectorAll(".action-menu-trigger").forEach(function (trigger) {
        var panel = trigger.closest(".panel");
        var tableViewport = trigger.closest(".table-responsive");
        trigger.addEventListener("shown.bs.dropdown", function () {
            if (panel) { panel.classList.add("action-dropdown-open"); }
            if (tableViewport) { tableViewport.classList.add("action-dropdown-open"); }
        });
        trigger.addEventListener("hidden.bs.dropdown", function () {
            if (panel) { panel.classList.remove("action-dropdown-open"); }
            if (tableViewport) { tableViewport.classList.remove("action-dropdown-open"); }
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
