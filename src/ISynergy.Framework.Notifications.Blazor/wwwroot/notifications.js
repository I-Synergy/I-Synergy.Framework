/**
 * Opens the pop-up as a modal dialog. The Escape key does not close it: the user answers with one of the buttons.
 * @param {HTMLDialogElement} dialog The dialog.
 */
export function open(dialog) {
  if (!dialog || dialog.open) {
    return;
  }

  dialog.addEventListener('cancel', event => event.preventDefault());
  // Chrome closes a dialog on the second Escape without asking, so the key itself is stopped as well.
  dialog.addEventListener('keydown', event => {
    if (event.key === 'Escape') {
      event.preventDefault();
    }
  });
  dialog.showModal();
}

/** Loads the newest version of the application, after a moment in which the answer is stored. */
export function reload() {
  setTimeout(() => location.reload(), 500);
}

const worker = new URL('notifications-worker.js', import.meta.url);
let listener = null;

/**
 * Passes what the service worker tells on to the application.
 * @param {object} host The component that is told.
 */
export function listen(host) {
  unlisten();

  if (!('serviceWorker' in navigator)) {
    return;
  }

  listener = event => {
    if (event.data?.source === 'isynergy-notifications') {
      host.invokeMethodAsync('OnNotified', event.data.opened === true);
    }
  };
  navigator.serviceWorker.addEventListener('message', listener);
}

/** Stops passing on. */
export function unlisten() {
  if (listener) {
    navigator.serviceWorker.removeEventListener('message', listener);
    listener = null;
  }
}

/**
 * Tells whether the browser may show notifications.
 * @returns {string} granted, denied, default (not asked yet) or unsupported.
 */
export function getPermission() {
  const supported = 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window;
  return supported ? Notification.permission : 'unsupported';
}

/**
 * Asks the user for permission. Call it right after a click.
 * @returns {Promise<string>} The new permission.
 */
export async function askPermission() {
  return getPermission() === 'default' ? await Notification.requestPermission() : getPermission();
}

/**
 * Subscribes this browser, or returns the subscription it already has.
 * @param {string} serverKey The public key of the server, as base64url.
 * @returns {Promise<string[]>} The address, the public key and the secret of the browser.
 */
export async function subscribe(serverKey) {
  const registration = await getActive(await navigator.serviceWorker.register(worker));
  let subscription = await registration.pushManager.getSubscription();

  // A subscription belongs to one server key for ever.
  if (subscription && encode(subscription.options.applicationServerKey) !== serverKey) {
    await subscription.unsubscribe();
    subscription = null;
  }

  subscription ??= await registration.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: decode(serverKey) });
  return [subscription.endpoint, encode(subscription.getKey('p256dh')), encode(subscription.getKey('auth'))];
}

/**
 * Removes a notification of the browser, because the page shows it now.
 * @param {string} id The notification.
 */
export async function remove(id) {
  if (getPermission() !== 'granted') {
    return;
  }

  const registration = await navigator.serviceWorker.getRegistration(new URL('./', worker));
  const notifications = await registration?.getNotifications({ tag: id }) ?? [];
  notifications.forEach(notification => notification.close());
}

/** Waits until the worker runs; navigator.serviceWorker.ready only follows the worker of the page itself. */
function getActive(registration) {
  if (registration.active) {
    return registration;
  }

  return new Promise((resolve, reject) => {
    const next = registration.installing ?? registration.waiting;
    next.addEventListener('statechange', () => {
      if (next.state === 'activated') {
        resolve(registration);
      } else if (next.state === 'redundant') {
        reject(new Error('The service worker for notifications could not start.'));
      }
    });
  });
}

function encode(buffer) {
  return btoa(String.fromCodePoint(...new Uint8Array(buffer))).replaceAll('+', '-').replaceAll('/', '_').replaceAll('=', '');
}

function decode(text) {
  return Uint8Array.from(atob(text.replaceAll('-', '+').replaceAll('_', '/')), character => character.codePointAt(0));
}
