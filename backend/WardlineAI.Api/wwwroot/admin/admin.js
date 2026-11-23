// WardlineAI admin, no framework and no third-party script.
//
// Two rules run through all of it:
//
//  1. Nothing from the API is ever assigned to innerHTML. Every value reaches
//     the page as a text node (textContent) or as a form control's .value, so
//     a title containing markup is shown as the characters it is.
//  2. The token lives in this closure and nowhere else -- no localStorage, no
//     sessionStorage, no cookie -- so it is gone when the tab closes and a
//     script on another page could not read it even if one got in.

(function () {
    "use strict";

    var token = null;
    var items = [];
    var editing = null;

    // Set when a 401 ended the session under somebody who was still working,
    // so logging back in returns them to the form they had open.
    var resumeEditor = false;

    // --- tiny DOM helpers ----------------------------------------------------

    function byId(id) {
        return document.getElementById(id);
    }

    function el(tag, text, className) {
        var node = document.createElement(tag);

        if (text !== undefined && text !== null) {
            node.textContent = String(text);
        }

        if (className) {
            node.className = className;
        }

        return node;
    }

    function clear(node) {
        while (node.firstChild) {
            node.removeChild(node.firstChild);
        }
    }

    function status(message, isError) {
        var panel = byId("status");

        panel.textContent = message || "";
        panel.className = isError ? "error" : "";
        panel.hidden = !message;
    }

    // --- the API -------------------------------------------------------------

    var LABELS = {
        video: "Видео",
        story: "История",
        simulation: "Симулация",
        quiz: "Тест",
        testimonial: "Свидетелство",
        substance: "Азбука на наркотиците"
    };

    // Said out loud rather than left to a silent failure: an admin token lasts
    // an hour (Jwt:AdminTokenLifetimeMinutes), so this is a message people will
    // actually see in the middle of writing something.
    var SESSION_EXPIRED = "Сесията изтече. Влез отново.";

    var SESSION_RESUMED = "Влезе отново. Формата е както я остави.";

    // fetch rejects without a response for a dropped connection; the browser's
    // own message for that is in English, so it is replaced.
    var NO_CONNECTION = "Няма връзка със сървъра. Провери мрежата и опитай отново.";

    var NOT_ADMIN = "Този акаунт не е администратор.";

    var MODE_LABELS = {
        problem: "Имам проблем",
        parent: "Родител",
        friend: "Приятел"
    };

    function request(method, path, payload) {
        var options = {
            method: method,
            headers: {}
        };

        if (token) {
            options.headers["Authorization"] = "Bearer " + token;
        }

        if (payload !== undefined) {
            options.headers["Content-Type"] = "application/json";
            options.body = JSON.stringify(payload);
        }

        return fetch(path, options).catch(function () {
            // No response at all: offline, DNS, TLS, a dropped connection.
            throw new Error(NO_CONNECTION);
        }).then(function (response) {
            if (response.status === 204) {
                return null;
            }

            return response.text().then(function (text) {
                var parsed = null;

                if (text) {
                    try {
                        parsed = JSON.parse(text);
                    } catch (error) {
                        parsed = null;
                    }
                }

                if (response.ok) {
                    return parsed;
                }

                // The API's standard shape: { error: { code, message } }.
                var message = parsed && parsed.error && parsed.error.message
                    ? parsed.error.message
                    : "Неуспешна заявка (" + response.status + ").";

                if (response.status === 401) {
                    // Expired, or revoked. Either way the form stays put.
                    message = SESSION_EXPIRED;
                    sessionExpired();
                } else if (response.status === 403) {
                    message = NOT_ADMIN;
                }

                throw new Error(message);
            });
        });
    }

    // --- login ---------------------------------------------------------------

    function signIn(event) {
        event.preventDefault();

        var username = byId("login-username").value;
        var password = byId("login-password").value;

        byId("login-submit").disabled = true;
        status("Влизане…");

        // Deliberately not through request(): there is no token yet, and a
        // failure here must not call sessionExpired and loop.
        fetch("/auth/login", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ username: username, password: password })
        }).catch(function () {
            throw new Error(NO_CONNECTION);
        }).then(function (response) {
            if (response.status === 401) {
                throw new Error("Грешно потребителско име или парола.");
            }

            if (response.status === 429) {
                throw new Error("Твърде много опити. Изчакай малко и опитай отново.");
            }

            if (!response.ok) {
                throw new Error(NO_CONNECTION);
            }

            return response.json();
        }).then(function (session) {
            token = session.sessionToken;

            // The password field is emptied the moment it is no longer needed.
            byId("login-password").value = "";

            // The list is loaded before the page is revealed, so an account
            // that authenticates but is not an admin is told that instead of
            // being shown an admin screen it cannot use. A 403 here throws.
            return load().then(function () {
                byId("who").textContent = username;
                byId("session").hidden = false;
                byId("login-panel").hidden = true;
                byId("app").hidden = false;

                if (!resumeEditor) {
                    status("");

                    return;
                }

                // Back to the form they were filling in, fields and all: the
                // editor's DOM was never torn down.
                resumeEditor = false;
                byId("list-panel").hidden = true;
                byId("editor-panel").hidden = false;
                status(SESSION_RESUMED);
            });
        }).catch(function (error) {
            // Nothing is kept for a page this account cannot use.
            token = null;
            byId("app").hidden = true;
            byId("login-panel").hidden = false;
            status(error.message, true);
        }).then(function () {
            byId("login-submit").disabled = false;
        });
    }

    // Pressing "Изход": a deliberate exit, so nothing is kept.
    function signOut() {
        token = null;
        items = [];
        editing = null;
        resumeEditor = false;

        byId("session").hidden = true;
        byId("app").hidden = true;
        byId("editor-panel").hidden = true;
        byId("list-panel").hidden = false;
        byId("login-panel").hidden = false;
        byId("login-password").value = "";
        byId("editor-save").disabled = false;
    }

    // A 401 is not that. The token ran out under somebody who is still working,
    // so the editor is left exactly as it is -- which is the whole point of
    // telling them rather than failing quietly -- and `editing` is kept so the
    // save they were about to make still goes to the right item.
    function sessionExpired() {
        token = null;
        resumeEditor = !byId("editor-panel").hidden;

        byId("session").hidden = true;
        byId("app").hidden = true;
        byId("login-panel").hidden = false;
        byId("login-password").value = "";
        byId("editor-save").disabled = false;
    }

    // --- the list ------------------------------------------------------------

    // Throws on failure: the caller decides what that means.
    function load() {
        return request("GET", "/admin/education").then(function (rows) {
            items = rows || [];
            renderList();
        });
    }

    // Reloading while already signed in: a failure is shown and the page stays
    // where it is.
    function refresh() {
        return load().then(function () {
            status("");
        }).catch(function (error) {
            status(error.message, true);
        });
    }

    function renderList() {
        var body = byId("list-body");

        clear(body);

        byId("list-empty").hidden = items.length > 0;
        byId("list").hidden = items.length === 0;

        items.forEach(function (item) {
            var row = document.createElement("tr");

            row.appendChild(el("td", item.title));
            row.appendChild(el("td", LABELS[item.contentType] || item.contentType));
            row.appendChild(el("td", item.category || "—"));

            var modes = item.targetModes && item.targetModes.length
                ? item.targetModes.map(function (mode) {
                    return MODE_LABELS[mode] || mode;
                }).join(", ")
                : "всички";

            row.appendChild(el("td", modes));
            row.appendChild(el("td", item.displayOrder));

            var state = document.createElement("td");

            if (item.isReadOnly) {
                state.appendChild(el("span", "само за четене", "tag locked"));
            } else if (item.isPublished) {
                state.appendChild(el("span", "публикувано", "tag"));
            } else {
                state.appendChild(el("span", "чернова", "tag draft"));
            }

            row.appendChild(state);

            var actions = document.createElement("td");

            actions.className = "actions";

            if (item.isReadOnly) {
                // Substance rows are rewritten from the bundled file on every
                // startup, so the API refuses to change them and the page does
                // not pretend otherwise.
                actions.appendChild(el("span", "от substances.json", "muted"));
            } else {
                var toggle = el("button", item.isPublished ? "Скрий" : "Публикувай", "secondary small");

                toggle.type = "button";
                toggle.addEventListener("click", function () {
                    setPublished(item, !item.isPublished);
                });
                actions.appendChild(toggle);

                var edit = el("button", "Редактирай", "secondary small");

                edit.type = "button";
                edit.addEventListener("click", function () {
                    openEditor(item);
                });
                actions.appendChild(edit);

                var remove = el("button", "Изтрий", "danger small");

                remove.type = "button";
                remove.addEventListener("click", function () {
                    destroy(item);
                });
                actions.appendChild(remove);
            }

            row.appendChild(actions);
            body.appendChild(row);
        });
    }

    function setPublished(item, published) {
        var payload = toPayload(item);

        payload.isPublished = published;

        status("Запазване…");

        request("PUT", "/admin/education/" + item.contentId, payload).then(function () {
            return refresh();
        }).catch(function (error) {
            status(error.message, true);
        });
    }

    function destroy(item) {
        if (!window.confirm("Да изтрия ли „" + item.title + "“? Това е необратимо.")) {
            return;
        }

        status("Изтриване…");

        request("DELETE", "/admin/education/" + item.contentId).then(function () {
            return refresh();
        }).catch(function (error) {
            status(error.message, true);
        });
    }

    function toPayload(item) {
        return {
            title: item.title,
            slug: item.slug,
            contentType: item.contentType,
            body: item.body,
            targetModes: item.targetModes || [],
            category: item.category,
            displayOrder: item.displayOrder,
            isPublished: item.isPublished
        };
    }

    // --- the editor ----------------------------------------------------------

    function openEditor(item) {
        editing = item || null;

        byId("editor-title").textContent = item ? "Редактиране" : "Нов материал";
        byId("field-title").value = item ? item.title : "";
        byId("field-slug").value = item && item.slug ? item.slug : "";
        byId("field-category").value = item && item.category ? item.category : "";
        byId("field-order").value = item ? item.displayOrder : 0;
        byId("field-published").checked = item ? item.isPublished : false;
        byId("field-type").value = item ? item.contentType : "video";
        byId("field-type").disabled = Boolean(item);

        ["problem", "parent", "friend"].forEach(function (mode) {
            byId("mode-" + mode).checked = Boolean(
                item && item.targetModes && item.targetModes.indexOf(mode) >= 0);
        });

        buildBodyFields(byId("field-type").value, item ? item.body : null);

        byId("editor-panel").hidden = false;
        byId("list-panel").hidden = true;
        status("");
    }

    function closeEditor() {
        editing = null;
        byId("editor-panel").hidden = true;
        byId("list-panel").hidden = false;
    }

    // One sub-form per content type. The five common types each get real
    // fields, so nobody types raw JSON.
    function buildBodyFields(type, body) {
        var host = byId("body-host");

        clear(host);

        if (type === "video") {
            host.appendChild(field("body-url", "Адрес на видеото (https)", body && body.url));
            host.appendChild(numberField(
                "body-duration", "Дължина (секунди)", body && body.durationSeconds, 1, 86400));
            return;
        }

        if (type === "testimonial") {
            host.appendChild(area("body-quote", "Цитат", body && body.quote));
            host.appendChild(field("body-author", "Автор", body && body.author));
            return;
        }

        if (type === "story") {
            host.appendChild(repeater(
                "paragraphs",
                "Абзаци",
                "Добави абзац",
                body && body.paragraphs ? body.paragraphs : [""],
                function (value) {
                    return area(null, "Абзац", value);
                }));
            return;
        }

        if (type === "simulation") {
            host.appendChild(repeater(
                "steps",
                "Стъпки",
                "Добави стъпка",
                body && body.steps ? body.steps : [null],
                function (step) {
                    var wrap = document.createElement("div");

                    wrap.appendChild(area(null, "Въпрос", step && step.prompt));
                    wrap.appendChild(repeater(
                        "choices",
                        "Възможности (поне 2)",
                        "Добави възможност",
                        step && step.choices && step.choices.length ? step.choices : ["", ""],
                        function (choice) {
                            return field(null, "Възможност", choice);
                        }));

                    return wrap;
                }));
            return;
        }

        if (type === "quiz") {
            host.appendChild(repeater(
                "questions",
                "Въпроси",
                "Добави въпрос",
                body && body.questions ? body.questions : [null],
                function (question) {
                    var wrap = document.createElement("div");

                    wrap.appendChild(area(null, "Въпрос", question && question.prompt));
                    wrap.appendChild(repeater(
                        "options",
                        "Отговори (поне 2)",
                        "Добави отговор",
                        question && question.options && question.options.length
                            ? question.options
                            : ["", ""],
                        function (option) {
                            return field(null, "Отговор", option);
                        }));
                    wrap.appendChild(numberField(
                        null,
                        "Номер на верния отговор (първият е 0)",
                        question ? question.correctIndex : 0,
                        0,
                        9));

                    return wrap;
                }));
        }
    }

    function labelled(id, text, control) {
        var wrap = document.createElement("div");
        var label = el("label", text);

        if (id) {
            control.id = id;
            label.htmlFor = id;
        }

        wrap.appendChild(label);
        wrap.appendChild(control);

        return wrap;
    }

    function field(id, text, value) {
        var input = document.createElement("input");

        input.type = "text";
        input.value = value === undefined || value === null ? "" : String(value);
        input.setAttribute("data-value", "text");

        return labelled(id, text, input);
    }

    function area(id, text, value) {
        var input = document.createElement("textarea");

        input.value = value === undefined || value === null ? "" : String(value);
        input.setAttribute("data-value", "text");

        return labelled(id, text, input);
    }

    function numberField(id, text, value, min, max) {
        var input = document.createElement("input");

        input.type = "number";
        input.min = String(min);
        input.max = String(max);
        input.value = value === undefined || value === null ? String(min) : String(value);
        input.setAttribute("data-value", "number");

        return labelled(id, text, input);
    }

    // A repeatable group. The DOM is the state: reading a body back walks these
    // nodes, so there is nothing to keep in sync.
    function repeater(name, legendText, addText, values, buildOne) {
        var group = document.createElement("fieldset");

        group.setAttribute("data-repeater", name);
        group.appendChild(el("legend", legendText));

        var list = document.createElement("div");

        list.setAttribute("data-items", name);
        group.appendChild(list);

        function addItem(value) {
            var item = document.createElement("div");

            item.className = "repeat-item";
            item.setAttribute("data-item", name);
            item.appendChild(buildOne(value));

            var remove = el("button", "Премахни", "secondary small");

            remove.type = "button";
            remove.addEventListener("click", function () {
                list.removeChild(item);
            });

            item.appendChild(remove);
            list.appendChild(item);
        }

        (values && values.length ? values : [null]).forEach(addItem);

        var add = el("button", addText, "secondary small");

        add.type = "button";
        add.addEventListener("click", function () {
            addItem(null);
        });

        group.appendChild(add);

        return group;
    }

    // --- reading the editor back --------------------------------------------

    function valueOf(scope, index) {
        var inputs = scope.querySelectorAll("[data-value]");

        return inputs.length > index ? inputs[index] : null;
    }

    // Direct children only, so a nested repeater's items are not collected by
    // its parent.
    function itemsOf(scope, name) {
        var list = scope.querySelector('[data-items="' + name + '"]');

        if (!list) {
            return [];
        }

        return Array.prototype.filter.call(list.children, function (child) {
            return child.getAttribute("data-item") === name;
        });
    }

    function textsOf(scope, name) {
        return itemsOf(scope, name).map(function (item) {
            var input = item.querySelector("[data-value]");

            return input ? input.value.trim() : "";
        }).filter(function (text) {
            return text.length > 0;
        });
    }

    function collectBody(type) {
        var host = byId("body-host");

        if (type === "video") {
            return {
                url: byId("body-url").value.trim(),
                durationSeconds: Number(byId("body-duration").value)
            };
        }

        if (type === "testimonial") {
            return {
                quote: byId("body-quote").value.trim(),
                author: byId("body-author").value.trim()
            };
        }

        if (type === "story") {
            return { paragraphs: textsOf(host, "paragraphs") };
        }

        if (type === "simulation") {
            return {
                steps: itemsOf(host, "steps").map(function (step) {
                    var prompt = valueOf(step, 0);

                    return {
                        prompt: prompt ? prompt.value.trim() : "",
                        choices: textsOf(step, "choices")
                    };
                })
            };
        }

        if (type === "quiz") {
            return {
                questions: itemsOf(host, "questions").map(function (question) {
                    var prompt = valueOf(question, 0);
                    var numbers = question.querySelectorAll('[data-value="number"]');
                    var correct = numbers.length ? Number(numbers[numbers.length - 1].value) : 0;

                    return {
                        prompt: prompt ? prompt.value.trim() : "",
                        options: textsOf(question, "options"),
                        correctIndex: correct
                    };
                })
            };
        }

        return {};
    }

    function save(event) {
        event.preventDefault();

        var type = byId("field-type").value;

        var modes = ["problem", "parent", "friend"].filter(function (mode) {
            return byId("mode-" + mode).checked;
        });

        var slug = byId("field-slug").value.trim();
        var category = byId("field-category").value.trim();

        var payload = {
            title: byId("field-title").value.trim(),
            slug: slug.length ? slug : null,
            contentType: type,
            body: collectBody(type),
            targetModes: modes,
            category: category.length ? category : null,
            displayOrder: Number(byId("field-order").value),
            isPublished: byId("field-published").checked
        };

        byId("editor-save").disabled = true;
        status("Запазване…");

        var pending = editing
            ? request("PUT", "/admin/education/" + editing.contentId, payload)
            : request("POST", "/admin/education", payload);

        pending.then(function () {
            closeEditor();

            return refresh();
        }).catch(function (error) {
            // The API's message names the field and the rule, so it is shown
            // as it came rather than replaced with something vaguer.
            status(error.message, true);
        }).then(function () {
            byId("editor-save").disabled = false;
        });
    }

    // --- wiring --------------------------------------------------------------

    byId("login-form").addEventListener("submit", signIn);
    byId("sign-out").addEventListener("click", signOut);
    byId("new-item").addEventListener("click", function () {
        openEditor(null);
    });
    byId("editor-form").addEventListener("submit", save);
    byId("editor-cancel").addEventListener("click", closeEditor);
    byId("field-type").addEventListener("change", function () {
        buildBodyFields(byId("field-type").value, null);
    });
}());
