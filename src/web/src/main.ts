// A placeholder page: it shows that the site, the script and the API are
// served together. Nothing about it is a design.
type About = { service: string; version: string };

const app = document.getElementById('app');
if (app) {
  const heading = document.createElement('h1');
  heading.textContent = 'Escala';
  const status = document.createElement('p');
  status.textContent = 'Nothing is here yet.';
  app.append(heading, status);

  fetch('/api')
    .then(response => response.json() as Promise<About>)
    .then(about => {
      status.textContent = `Nothing is here yet. Build ${about.version}.`;
    })
    .catch(() => {});
}
