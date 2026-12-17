
export const buildGoogleAdsPayload = (form) => {
  const customerId = "1234567890";

  return {
    customerId,

    campaignBudgetOperation: {
      create: {
        name: `${form.name} Budget`,
        amountMicros: String(form.budgetMicros),
        deliveryMethod: "STANDARD",
      },
    },

    campaignOperation: {
      create: {
        name: form.name,
        status: form.status,
        advertisingChannelType: form.advertisingChannelType,
        biddingStrategyType: form.biddingStrategyType,
        campaignBudget:
          `customers/${customerId}/campaignBudgets/-1`,
        startDate: form.startDate,
        endDate: form.endDate,
      },
    },

    adGroupOperation: {
      create: {
        name: form.adGroupName,
        status: "ENABLED",
        type: "SEARCH_STANDARD",
      },
    },

    adGroupAdOperation: {
      create: {
        status: "ENABLED",
        ad: {
          finalUrls: [form.adFinalUrl],
          responsiveSearchAd: {
            headlines: form.headlines.map((text) => ({ text })),
            descriptions: form.descriptions.map((text) => ({ text })),
            path1: form.path1,
            path2: form.path2,
          },
        },
      },
    },
  };
};
