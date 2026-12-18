module.exports = { '/api/**': { target: process.env.UPLIFT_API || 'http://127.0.0.1:5245' } };
