import type { NextConfig } from 'next';

// The .NET service beside this one. In the Container App it is a second
// container in the same replica, reached on localhost and never from outside;
// on a developer's machine it is `dotnet run` on the same port. This is read
// when the site is built, so the address is the same everywhere.
const api = process.env.ESCALA_API_URL ?? 'http://127.0.0.1:8081';

// The site's address, and the other names it answers to: the one it had
// first and `www`. A request to one of those is sent on to the same page at
// the site's address, so a session is only ever kept there.
const address = 'insideescala.com';
const firstName = 'escala.projecteuthyna.com';
const otherNames = [firstName, 'www.insideescala.com'];

// The first survey. Residents were given the site's first name as the place
// to take it, so that name by itself still leads to it.
const firstSurvey = '/surveys/resident-app';

const config: NextConfig = {
  // A self-contained server, copied into the image without node_modules.
  output: 'standalone',
  // The words of the pages about the site are read when a page is asked for, so they go along.
  outputFileTracingIncludes: { '/*': ['./text/*.md'] },
  poweredByHeader: false,
  // `npm run check` checks the types; the build does not do it a second time.
  typescript: { ignoreBuildErrors: true },

  // The browser only ever talks to this server. What the pages ask of the
  // API, and the paths sign-in goes through, are handed on to the .NET
  // service, so its cookies are set on the site's own address. `fallback`
  // runs after every route this app has, so a path is handed on only when
  // nothing here answers it.
  async redirects() {
    return [
      { source: '/', has: [{ type: 'host' as const, value: firstName }], destination: `https://${address}${firstSurvey}`, permanent: false },
      ...otherNames.map((name) => ({
        source: '/:path*',
        has: [{ type: 'host' as const, value: name }],
        destination: `https://${address}/:path*`,
        permanent: false,
      })),
      // Where signing in on the phone app ends. The phone gives it to the app, so a browser is only here by mistake.
      { source: '/app/signed-in', destination: '/', permanent: false },
      // The first survey's address from when it was the only one.
      { source: '/survey', destination: firstSurvey, permanent: false },
      // Where the admin pages were before they were one place.
      { source: '/membership', destination: '/admin/people', permanent: false },
      { source: '/membership/letter/:id', destination: '/admin/letter/:id', permanent: false },
      { source: '/results', destination: '/admin/surveys', permanent: false },
      { source: '/surveys/:slug/results', destination: '/admin/surveys/:slug', permanent: false },
    ];
  },

  // What Apple reads to know which app is ours. It has no ending to say what it is.
  async headers() {
    return [{ source: '/.well-known/apple-app-site-association', headers: [{ key: 'content-type', value: 'application/json' }] }];
  },

  async rewrites() {
    return {
      beforeFiles: [],
      afterFiles: [],
      fallback: [
        { source: '/api/:path*', destination: `${api}/api/:path*` },
        { source: '/api', destination: `${api}/api` },
        ...['/signin', '/signout', '/signin-oidc', '/signout-callback-oidc', '/app/signin'].map((path) => ({ source: path, destination: `${api}${path}` })),
        // The connector, and the two documents a client reads to find where to sign in to it.
        ...['/mcp', '/.well-known/oauth-authorization-server', '/.well-known/oauth-protected-resource', '/.well-known/oauth-protected-resource/:path*']
          .map((path) => ({ source: path, destination: `${api}${path}` })),
      ],
    };
  },
};

export default config;
