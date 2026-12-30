// RedTime : prévient l'agent quand une fenêtre s'ouvre, se ferme ou passe devant.
// Le titre n'est envoyé que si l'agent le demande, donc seulement pour un émulateur.
// Tout part en texte : KWin choisit sinon lui-même le type des nombres.
(function () {
    const service = "@SERVICE@";
    const path = "/io/github/ouicmoijim/RedTime/Windows";
    const iface = "io.github.ouicmoijim.RedTime.Windows";

    function idOf(window) {
        return window ? String(window.internalId) : "";
    }

    // Le bureau et les panneaux ne sont pas une app.
    function isShell(window) {
        return window.desktopWindow || window.dock || window.onScreenDisplay || window.notification;
    }

    function add(window) {
        if (!window || isShell(window)) {
            return;
        }

        const id = idOf(window);
        const app = String(window.desktopFileName || window.resourceClass || "");
        const kind = window.normalWindow && !window.skipTaskbar ? "app" : "other";
        callDBus(service, path, iface, "Add", id, String(window.pid), app, kind, function (wanted) {
            if (!wanted) {
                return;
            }

            const send = function () {
                callDBus(service, path, iface, "SetTitle", id, String(window.caption));
            };
            window.captionChanged.connect(send);
            send();
        });
    }

    function remove(window) {
        callDBus(service, path, iface, "Remove", idOf(window));
    }

    function activate(window) {
        callDBus(service, path, iface, "Activate", window && isShell(window) ? "" : idOf(window));
    }

    callDBus(service, path, iface, "Reset");

    // Les noms de gauche sont ceux de Plasma 6, ceux de droite de Plasma 5.
    (workspace.windowList ? workspace.windowList() : workspace.clientList()).forEach(add);
    (workspace.windowAdded || workspace.clientAdded).connect(add);
    (workspace.windowRemoved || workspace.clientRemoved).connect(remove);
    (workspace.windowActivated || workspace.clientActivated).connect(activate);
    activate(workspace.activeWindow || workspace.activeClient);
})();
