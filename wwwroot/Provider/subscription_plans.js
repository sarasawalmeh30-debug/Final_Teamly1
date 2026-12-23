// Plan prices are display data; the provider account type is loaded from the API.
window.TEAMLY_PROVIDER_PLAN_OPTIONS = {
    individual: {
        free: { id: "free", name: "Free", price: 0, currency: "JOD", billing: "month" },
        professional: { id: "professional", name: "Professional", price: 7.08, currency: "JOD", billing: "month" },
        business: { id: "business", name: "Business", price: 10.63, currency: "JOD", billing: "month" }
    },
    company: {
        free: { id: "free", name: "Free", price: 0, currency: "JOD", billing: "month" },
        professional: { id: "professional", name: "Professional", price: 14.17, currency: "JOD", billing: "month" },
        business: { id: "business", name: "Business", price: 21.26, currency: "JOD", billing: "month" }
    }
};
window.TEAMLY_PROVIDER_ACCOUNT_TYPE = "individual";
window.TEAMLY_PROVIDER_PLANS = window.TEAMLY_PROVIDER_PLAN_OPTIONS.individual;
