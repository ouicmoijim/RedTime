// SPDX-License-Identifier: MIT
// Tells the RedTime agent when a window opens, closes or comes to the front.
// A title is sent only when the agent asks for it, which it does for emulators.

import Gio from 'gi://Gio';
import GLib from 'gi://GLib';
import Meta from 'gi://Meta';
import Shell from 'gi://Shell';

import {Extension} from 'resource:///org/gnome/shell/extensions/extension.js';

const SERVICE = 'io.github.ouicmoijim.RedTime';
const PATH = '/io/github/ouicmoijim/RedTime/Windows';
const INTERFACE = 'io.github.ouicmoijim.RedTime.Windows';

export default class RedTimeExtension extends Extension {
    enable() {
        this._windows = new Map();
        this._agent = null;
        this._display = global.display;
        this._signals = [
            this._display.connect('window-created', (_display, window) => this._add(window)),
            this._display.connect('notify::focus-window', () => this._activate()),
        ];
        this._refresh = Gio.DBus.session.signal_subscribe(
            SERVICE, INTERFACE, 'Refresh', PATH, null, Gio.DBusSignalFlags.NONE, () => this._sendAll());
        this._watch = Gio.bus_watch_name(
            Gio.BusType.SESSION, SERVICE, Gio.BusNameWatcherFlags.NONE,
            (_connection, _name, owner) => {
                this._agent = owner;
                this._sendAll();
            },
            () => {
                this._agent = null;
            });
    }

    disable() {
        Gio.bus_unwatch_name(this._watch);
        Gio.DBus.session.signal_unsubscribe(this._refresh);
        for (const id of this._signals)
            this._display.disconnect(id);

        // Without this extension the agent no longer knows what is in front.
        this._call('Reset');
        for (const window of [...this._windows.keys()])
            this._forget(window);

        this._windows = null;
        this._signals = null;
        this._display = null;
        this._agent = null;
    }

    _sendAll() {
        this._call('Reset');
        for (const window of [...this._windows.keys()])
            this._forget(window);

        for (const actor of global.get_window_actors())
            this._add(actor.meta_window);

        this._activate();
    }

    _add(window) {
        if (!this._agent || !window || this._windows.has(window))
            return;

        const signals = [window.connect('unmanaged', () => {
            this._call('Remove', idOf(window));
            this._forget(window);
        })];
        this._windows.set(window, signals);

        const isApp = window.get_window_type() === Meta.WindowType.NORMAL && !window.is_skip_taskbar();
        this._call('Add', idOf(window), `${window.get_pid()}`, appIdOf(window), isApp ? 'app' : 'other', wanted => {
            if (!wanted || !this._windows?.has(window))
                return;

            const send = () => this._call('SetTitle', idOf(window), window.get_title() ?? '');
            signals.push(window.connect('notify::title', send));
            send();
        });
    }

    _forget(window) {
        for (const id of this._windows.get(window) ?? [])
            window.disconnect(id);

        this._windows.delete(window);
    }

    _activate() {
        const window = this._display.focus_window;
        const isShell = !window || [Meta.WindowType.DESKTOP, Meta.WindowType.DOCK].includes(window.get_window_type());
        if (!isShell)
            this._add(window);

        this._call('Activate', isShell ? '' : idOf(window));
    }

    // Every argument is a string. An optional last function receives the answer.
    _call(method, ...args) {
        if (!this._agent)
            return;

        const answered = typeof args.at(-1) === 'function' ? args.pop() : null;
        Gio.DBus.session.call(
            this._agent, PATH, INTERFACE, method,
            args.length ? new GLib.Variant(`(${'s'.repeat(args.length)})`, args) : null,
            answered ? new GLib.VariantType('(b)') : null,
            Gio.DBusCallFlags.NO_AUTO_START, -1, null,
            (connection, result) => {
                try {
                    const reply = connection.call_finish(result);
                    answered?.(reply.deepUnpack()[0]);
                } catch {
                    // The agent just stopped. It will ask for everything again when it is back.
                }
            });
    }
}

function idOf(window) {
    return `${window.get_id()}`;
}

function appIdOf(window) {
    const app = Shell.WindowTracker.get_default().get_window_app(window);
    const id = app?.get_id() ?? '';

    // GNOME makes up an identifier for a window it cannot match to an app.
    return window.get_sandboxed_app_id()
        || (id.startsWith('window:') ? '' : id)
        || window.get_gtk_application_id()
        || window.get_wm_class()
        || '';
}
