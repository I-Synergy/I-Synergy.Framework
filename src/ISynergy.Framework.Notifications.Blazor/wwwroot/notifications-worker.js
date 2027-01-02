/* Shows a notification of the browser while the application is closed. This worker handles no requests of the page, so it does
   not get in the way of a service worker of the application itself. */

const source = 'isynergy-notifications';

// The address where the application starts: everything before the folder of this package.
const start = new URL(self.registration.scope.split('/_content/')[0] + '/');

// Safari withdraws the permission when a message arrives without a notification, also when the page is open.
const alwaysShows = /^((?!chrome|chromium|android|crios|fxios|firefox).)*safari/i.test(self.navigator.userAgent);

self.addEventListener('install', () => self.skipWaiting());

self.addEventListener('push', event => event.waitUntil(receive(event.data)));

self.addEventListener('notificationclick', event => {
  event.notification.close();
  event.waitUntil(openApplication());
});

async function receive(data) {
  const message = read(data);
  const pages = await getPages();
  const visible = pages.filter(page => page.visibilityState === 'visible');

  // An open page shows the message itself, as a pop-up.
  visible.forEach(page => page.postMessage({ source, opened: false }));

  if (message && (visible.length === 0 || alwaysShows)) {
    await self.registration.showNotification(message.title, {
      body: message.body,
      lang: message.language,
      dir: 'auto',
      tag: message.id,
      icon: new URL('favicon.ico', start).href
    });
  }
}

async function openApplication() {
  const [page] = await getPages();

  if (!page) {
    await self.clients.openWindow(start.href);
    return;
  }

  page.postMessage({ source, opened: true });
  await page.focus();
}

async function getPages() {
  const pages = await self.clients.matchAll({ type: 'window', includeUncontrolled: true });
  return pages.filter(page => page.url.startsWith(start.href));
}

function read(data) {
  try {
    return data?.json();
  } catch {
    return null;
  }
}
