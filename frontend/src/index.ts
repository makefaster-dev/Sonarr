import './polyfills';
import 'Styles/globals.css';
import './index.css';

const initializeUrl = `${
  window.Sonarr.urlBase
}/initialize.json?t=${Date.now()}`;
const response = await fetch(initializeUrl);

window.Sonarr = await response.json();

// The app cannot render until these requests resolve, but it only issues
// them once its bundles have loaded and executed. Starting them here lets
// them download in parallel with the bundles; the app's fetch layer
// consumes each in-flight response instead of requesting it again.
const bootPaths = [
  '/settings/ui',
  '/command',
  '/localization/language',
  '/customFilter',
  '/series',
  '/system/status',
  '/tag',
  '/localization',
  '/qualityprofile',
  '/language',
  '/indexerFlag',
];

window.sonarrBootPrefetch = new Map(
  bootPaths.map((path) => {
    const url = `${window.Sonarr.urlBase}/api/v5${path}`;

    return [
      url,
      fetch(url, {
        headers: {
          Accept: 'application/json',
          'Content-Type': 'application/json',
          'X-Api-Key': window.Sonarr.apiKey,
          'X-Sonarr-Client': 'Sonarr',
        },
      }),
    ];
  })
);

/* eslint-disable no-undef, @typescript-eslint/ban-ts-comment */
// @ts-ignore 2304
__webpack_public_path__ = `${window.Sonarr.urlBase}/`;
/* eslint-enable no-undef, @typescript-eslint/ban-ts-comment */

const error = console.error;

// Monkey patch console.error to filter out some warnings from React
// TODO: Remove this after the great TypeScript migration

// eslint-disable-next-line @typescript-eslint/no-explicit-any
function logError(...parameters: any[]) {
  const filter = parameters.find((parameter) => {
    return (
      typeof parameter === 'string' &&
      (parameter.includes(
        'Support for defaultProps will be removed from function components in a future major release'
      ) ||
        parameter.includes(
          'findDOMNode is deprecated and will be removed in the next major release'
        ))
    );
  });

  if (!filter) {
    error(...parameters);
  }
}

console.error = logError;

const { bootstrap } = await import('./bootstrap');

await bootstrap();
