import { GameServer } from './server';

export { GameServer } from './server';
export * from './tableSession';
export * from './protocol';

// Only actually start listening when this file is run directly (e.g. `npm start`),
// not when imported as a library by tests or other packages.
if (require.main === module) {
  const PORT = Number(process.env.PORT ?? 8080);
  new GameServer(PORT);
  // eslint-disable-next-line no-console
  console.log(`Estimation game server listening on ws://localhost:${PORT}`);
}
