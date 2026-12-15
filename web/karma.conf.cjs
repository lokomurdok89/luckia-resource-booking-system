module.exports = config => {
  config.set({
    frameworks: ['jasmine'],
    plugins: [require('karma-jasmine'), require('karma-chrome-launcher')],
    listenAddress: '127.0.0.1',
    hostname: '127.0.0.1',
  });
};
