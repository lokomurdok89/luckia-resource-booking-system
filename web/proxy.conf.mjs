export default {
  '/api/**': {
    target: process.env.LUCKIA_API_PROXY_TARGET || 'http://localhost:5080',
    changeOrigin: true,
    ws: true,
  },
};
