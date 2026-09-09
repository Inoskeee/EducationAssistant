// Production defaults. `ng build --configuration development` (and `ng serve`) replace this file
// with environment.development.ts — see angular.json "fileReplacements".
export const environment = {
  production: true,
  // '' = same origin. The API is reached through a reverse proxy (/api → InternalApi), see deploy/nginx.conf.
  apiBaseUrl: ''
};
