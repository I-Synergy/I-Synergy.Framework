/** Gets the time zone of the browser, for example "Europe/Amsterdam". */
export function getTimeZone() {
  return Intl.DateTimeFormat().resolvedOptions().timeZone;
}
