/*
  CheckerenList EFB App for MSFS 2024.

  A minimal EFB app that shows CheckerenList's local loopback checklist page inside an <iframe>.
  Plain JavaScript, no build step; uses the globals the EFB provides:
    window.EFB_API   the EFB container (exposes use())
    window.msfssdk   @microsoft/msfs-sdk (DisplayComponent, FSComponent, Subject)

  The app must talk to the desktop app on this PC only:
    page        http://127.0.0.1:8787/efb       (large, high-contrast checklist view)
    health      http://127.0.0.1:8787/efb/ping  (HTTP 200 + Access-Control-Allow-Origin: *)
  Start CheckerenList and turn on the local Mobile Checklist server; the page reloads by itself
  when the server comes up.
*/
(function () {
  'use strict';

  var IFRAME_URL = 'http://127.0.0.1:8787/efb';
  var HEALTH_CHECK_URL = 'http://127.0.0.1:8787/efb/ping';
  var APP_NAME = 'CheckerenList';
  var INTERNAL_NAME = 'CheckerenList';
  var VERSION = '0.6.32';

  var EFB_API_VERSION = '1.0.3';
  var BASE_URL = 'coui://html_ui/efb_ui/efb_apps/' + INTERNAL_NAME;
  var HEALTH_POLL_MS = 2000;
  var STYLE_ID = 'efb-cl-app-style-' + INTERNAL_NAME;
  var UNREACHABLE_TEXT = 'CheckerenList is not running. Start CheckerenList on this PC and turn on the ' +
    'local Mobile Checklist server. This page loads automatically when the server is up.';

  function getSdk() {
    return window.msfssdk || (typeof msfssdk !== 'undefined' ? msfssdk : null);
  }

  function injectStyle() {
    if (document.getElementById(STYLE_ID)) return;
    // Deliberately plain CSS (no calc(), variables, grid): the sim's browser is old.
    var css =
      '.cl-efb-root{position:absolute;left:0;top:0;right:0;bottom:0;width:100%;height:100%;' +
      'overflow:hidden;background:#000;}' +
      '.cl-efb-host{position:absolute;left:0;top:0;right:0;bottom:0;overflow:hidden;}' +
      '.cl-efb-frame{position:absolute;left:0;top:0;width:100%;height:100%;border:0;background:#000;}' +
      '.cl-efb-msg{position:absolute;left:50%;top:50%;width:76%;margin-left:-38%;margin-top:-70px;' +
      'padding:18px;box-sizing:border-box;text-align:center;font:18px/24px Arial,sans-serif;' +
      'color:#fff;background:rgba(120,25,25,.94);border-radius:10px;z-index:5;}' +
      '.cl-efb-hidden{display:none;}';
    var el = document.createElement('style');
    el.id = STYLE_ID;
    el.type = 'text/css';
    el.appendChild(document.createTextNode(css));
    document.head.appendChild(el);
  }

  function createViewClass(sdk) {
    return class CheckerenListView extends sdk.DisplayComponent {
      constructor(props) {
        super(props);
        this.rootRef = sdk.FSComponent.createRef();
        this.frameHost = sdk.FSComponent.createRef();
        this.frame = null;
        this.frameLoaded = false;
        this.serverOk = null;
        this.healthTimer = null;
        this.destroyed = false;
        this.msgEl = null;
        this.pageKeyActions = new Map();
      }

      render() {
        var h = sdk.FSComponent.buildComponent;
        return h('div', { class: 'cl-efb-root', ref: this.rootRef },
          h('div', { class: 'cl-efb-host', ref: this.frameHost }),
          h('div', { class: 'cl-efb-msg cl-efb-hidden' })
        );
      }

      onAfterRender() {
        var root = this.rootRef.instance;
        if (!root) return;
        this.msgEl = root.querySelector('.cl-efb-msg');
        this.createFrame();
        this.startHealthCheck();
      }

      createFrame() {
        var host = this.frameHost.instance;
        if (!host || this.destroyed) return;
        if (this.frame) {
          this.frame.onload = null;
          try { this.frame.src = 'about:blank'; } catch (_) { }
          if (this.frame.parentNode) this.frame.parentNode.removeChild(this.frame);
        }

        var self = this;
        var f = document.createElement('iframe');
        f.className = 'cl-efb-frame';
        f.setAttribute('frameborder', '0');
        f.onload = function () {
          self.frameLoaded = true;
          self.updateMessage();
        };
        this.frameLoaded = false;
        this.frame = f;
        host.appendChild(f);
        f.src = IFRAME_URL;
      }

      startHealthCheck() {
        if (!HEALTH_CHECK_URL) return;
        var self = this;
        this.stopHealthCheck();
        this.checkHealth();
        this.healthTimer = window.setInterval(function () { self.checkHealth(); }, HEALTH_POLL_MS);
      }

      stopHealthCheck() {
        if (this.healthTimer !== null) {
          window.clearInterval(this.healthTimer);
          this.healthTimer = null;
        }
      }

      checkHealth() {
        if (this.destroyed || !HEALTH_CHECK_URL) return;
        var self = this;
        var xhr = new XMLHttpRequest();
        xhr.open('GET', HEALTH_CHECK_URL + (HEALTH_CHECK_URL.indexOf('?') < 0 ? '?' : '&') + 't=' + Date.now());
        xhr.timeout = 1500;
        xhr.onreadystatechange = function () {
          if (xhr.readyState !== 4 || self.destroyed) return;
          var ok = xhr.status === 200 && String(xhr.responseText || '').trim() === 'ok';
          var wasOk = self.serverOk;
          self.serverOk = ok;
          // Only reload when the server was known to be down; the initial frame is created in onAfterRender.
          if (ok && wasOk === false) self.createFrame();
          self.updateMessage();
        };
        try { xhr.send(); } catch (e) {
          this.serverOk = false;
          this.updateMessage();
        }
      }

      updateMessage() {
        if (!this.msgEl) return;
        if (this.serverOk === false) {
          this.msgEl.textContent = UNREACHABLE_TEXT;
          this.msgEl.className = 'cl-efb-msg';
        } else {
          this.msgEl.className = 'cl-efb-msg cl-efb-hidden';
        }
      }

      // EFB lifecycle (see efb_api AppView.d.ts in the MSFS SDK EFB sample).
      onOpen() { this.startHealthCheck(); }
      onResume() { this.startHealthCheck(); }
      onPause() { this.stopHealthCheck(); }
      onClose() { this.stopHealthCheck(); }
      onUpdate() {}
      routeGamepadInteractionEvent() {}
      handlePageKeyAction() {}

      destroy() {
        this.destroyed = true;
        this.stopHealthCheck();
        if (this.frame) {
          this.frame.onload = null;
          this.frame.src = 'about:blank';
        }
        super.destroy();
      }
    };
  }

  function registerApp() {
    var sdk = getSdk();
    var efb = window.EFB_API;
    if (!sdk || !efb || typeof efb.use !== 'function') return false;

    injectStyle();
    var View = createViewClass(sdk);

    class CheckerenListApp {
      constructor() {
        this.available = sdk.Subject.create(true);
        this.BootMode = 0;     // AppBootMode.COLD
        this.SuspendMode = 0;  // AppSuspendMode.SLEEP
        this._isReady = false;
        this._favoriteIndex = -1;
        this.bus = null;
      }

      get name() { return APP_NAME; }
      get internalName() { return INTERNAL_NAME; }
      get icon() { return BASE_URL + '/Assets/app-icon.svg'; }
      get isReady() { return this._isReady; }
      get favoriteIndex() { return this._favoriteIndex; }
      set favoriteIndex(value) { this._favoriteIndex = value; }
      get compatibleAircraftModels() { return undefined; }
      get unitsSettingsManager() { return this._unitsSettingsManager; }
      getIsSearchable() { return true; }
      getIsFavoritable() { return true; }
      getVersion() { return VERSION; }

      async install() { /* the page comes from IFRAME_URL */ }

      async _install(props) {
        this.bus = props && props.bus;
        this._unitsSettingsManager = props && props.unitsSettingsManager;
        this.notificationManager = props && props.notificationManager;
        this.efbSettingsManager = props && props.efbSettingsManager;
        this.options = props && props.options;
        await this.install(props);
        this._isReady = true;
        try {
          if (window.Coherent && typeof window.Coherent.trigger === 'function') {
            window.Coherent.trigger('EFB_APP_INSTALLED', APP_NAME, INTERNAL_NAME, EFB_API_VERSION, VERSION);
          }
        } catch (_) { /* informational only */ }
      }

      render() {
        return sdk.FSComponent.buildComponent(View, { bus: this.bus });
      }
    }

    // use() throws until the EFB has handed over its bus; the caller retries.
    efb.use(CheckerenListApp);
    return true;
  }

  var REGISTER_RETRY_MS = 100;
  var REGISTER_MAX_ATTEMPTS = 150;

  function registerWhenReady(attempt) {
    var registered = false;
    try {
      registered = registerApp();
    } catch (e) {
      registered = false;
    }
    if (!registered && attempt < REGISTER_MAX_ATTEMPTS) {
      window.setTimeout(function () { registerWhenReady(attempt + 1); }, REGISTER_RETRY_MS);
    }
  }

  registerWhenReady(1);
})();
