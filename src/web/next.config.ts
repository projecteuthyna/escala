import type { NextConfig } from 'next';

// The .NET service beside this one. In the Container App it is a second
// container in the same replica, reached on localhost and never from outside;
// on a developer's machine it is `dotnet run` on the same port. This is read
// when the site is built, so the address is the same everywhere.
const api = process.env.ESCALA_API_URL ?? 'http://127.0.0.1:8081';

// The site's address, and the other names it answers to: the one it had
// first, which residents were given, and `www`. A request to one of those is
// sent on to the same page at the site's address, so a session is only ever
// kept there.
const address = 'insideescala.com';
const otherNames = ['escala.projecteuthyna.com', 'www.insideescala.com'];

const config: NextConfig = {
  // A self-contained server, copied into the image without node_modules.
  output: 'standalone',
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
      ...otherNames.map((name) => ({
        source: '/:path*',
        has: [{ type: 'host' as const, value: name }],
        destination: `https://${address}/:path*`,
        permanent: false,
      })),
      // The first survey's address from when it was the only one, which is
      // the address residents were given.
      { source: '/survey', destination: '/surveys/resident-app', permanent: false },
    ];
  },

  async rewrites() {
    return {
      beforeFiles: [],
      afterFiles: [],
      fallback: [
        { source: '/api/:path*', destination: `${api}/api/:path*` },
        { source: '/api', destination: `${api}/api` },
        ...['/signin', '/signout', '/signin-oidc', '/signout-callback-oidc'].map((path) => ({ source: path, destination: `${api}${path}` })),
      ],
    };
  },
};

export default config;
