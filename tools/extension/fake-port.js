// The extension only knows the port of Brollo itself, which can be in use during a test.
const realFetch = globalThis.fetch;
globalThis.fetch = (address, options) =>
  realFetch(address.replace(':5210', `:${process.env.TEST_PORT}`), options);
