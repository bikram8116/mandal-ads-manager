import { Fragment, useCallback, useEffect, useState } from "react";
import {
  createMetaAdsCampaign,
  deleteMetaAdsCampaign,
  disconnectMetaAds,
  getMetaAdsAccounts,
  getMetaAdsCampaigns,
  getMetaAdsConnectUrl,
  getMetaAdsReports,
  updateMetaAdsCampaign,
} from "../services/adService";

const objectives = [
  { value: "OUTCOME_AWARENESS", label: "Awareness" },
  { value: "OUTCOME_TRAFFIC", label: "Traffic" },
  { value: "OUTCOME_ENGAGEMENT", label: "Engagement" },
  { value: "OUTCOME_LEADS", label: "Leads" },
  { value: "OUTCOME_APP_PROMOTION", label: "App promotion" },
  { value: "OUTCOME_SALES", label: "Sales" },
];

const optimizationGoalOptions = [
  { value: "AD_RECALL_LIFT", label: "Ad recall lift" },
  { value: "APP_INSTALLS", label: "App installs" },
  { value: "CONVERSATIONS", label: "Conversations" },
  { value: "ENGAGED_USERS", label: "Engaged users" },
  { value: "EVENT_RESPONSES", label: "Event responses" },
  { value: "IMPRESSIONS", label: "Impressions" },
  { value: "LANDING_PAGE_VIEWS", label: "Landing page views" },
  { value: "LEAD_GENERATION", label: "Lead generation" },
  { value: "LINK_CLICKS", label: "Link clicks" },
  { value: "OFFSITE_CONVERSIONS", label: "Offsite conversions" },
  { value: "PAGE_LIKES", label: "Page likes" },
  { value: "POST_ENGAGEMENT", label: "Post engagement" },
  { value: "REACH", label: "Reach" },
  { value: "THRUPLAY", label: "ThruPlay" },
  { value: "VALUE", label: "Value" },
  {
    value: "ADVERTISER_SILOED_VALUE",
    label: "Advertiser siloed value",
  },
  {
    value: "VISIT_INSTAGRAM_PROFILE",
    label: "Instagram profile visits",
  },
];

const optimizationGoalsByObjective = {
  OUTCOME_AWARENESS: [
    "AD_RECALL_LIFT",
    "IMPRESSIONS",
    "REACH",
    "THRUPLAY",
  ],
  OUTCOME_TRAFFIC: [
    "IMPRESSIONS",
    "LANDING_PAGE_VIEWS",
    "LINK_CLICKS",
    "REACH",
    "VISIT_INSTAGRAM_PROFILE",
  ],
  OUTCOME_ENGAGEMENT: [
    "CONVERSATIONS",
    "ENGAGED_USERS",
    "EVENT_RESPONSES",
    "PAGE_LIKES",
    "POST_ENGAGEMENT",
    "THRUPLAY",
  ],
  OUTCOME_LEADS: [
    "CONVERSATIONS",
    "LEAD_GENERATION",
    "OFFSITE_CONVERSIONS",
  ],
  OUTCOME_APP_PROMOTION: ["APP_INSTALLS", "OFFSITE_CONVERSIONS"],
  OUTCOME_SALES: [
    "ADVERTISER_SILOED_VALUE",
    "OFFSITE_CONVERSIONS",
    "VALUE",
  ],
};

const reservedOptimizationGoals = ["AD_RECALL_LIFT", "IMPRESSIONS", "REACH"];

const specialAdCategories = [
  { value: "NONE", label: "No special ad category" },
  { value: "HOUSING", label: "Housing" },
  { value: "EMPLOYMENT", label: "Employment" },
  { value: "CREDIT", label: "Credit" },
  {
    value: "FINANCIAL_PRODUCTS_SERVICES",
    label: "Financial products and services",
  },
  {
    value: "ISSUES_ELECTIONS_POLITICS",
    label: "Social issues, elections, or politics",
  },
  {
    value: "ONLINE_GAMBLING_AND_GAMING",
    label: "Online gambling and gaming",
  },
];

const placements = [
  { value: "facebook", label: "Facebook" },
  { value: "instagram", label: "Instagram" },
  { value: "audience_network", label: "Audience Network" },
  { value: "messenger", label: "Messenger" },
];

const callToActionTypes = [
  "LEARN_MORE",
  "SHOP_NOW",
  "SIGN_UP",
  "CONTACT_US",
  "DOWNLOAD",
  "GET_OFFER",
  "GET_QUOTE",
  "APPLY_NOW",
  "SUBSCRIBE",
  "WATCH_MORE",
  "CALL_NOW",
  "ORDER_NOW",
];

const reportPeriods = [
  { value: "last_7d", label: "Last 7 days" },
  { value: "last_30d", label: "Last 30 days" },
  { value: "last_90d", label: "Last 90 days" },
  { value: "this_month", label: "This month" },
  { value: "last_month", label: "Last month" },
];

const billingEventsByOptimizationGoal = {
  AD_RECALL_LIFT: ["IMPRESSIONS"],
  ADVERTISER_SILOED_VALUE: ["IMPRESSIONS"],
  APP_INSTALLS: ["APP_INSTALLS"],
  CONVERSATIONS: ["IMPRESSIONS"],
  ENGAGED_USERS: ["IMPRESSIONS"],
  EVENT_RESPONSES: ["IMPRESSIONS"],
  IMPRESSIONS: ["IMPRESSIONS"],
  LANDING_PAGE_VIEWS: ["IMPRESSIONS"],
  LEAD_GENERATION: ["IMPRESSIONS"],
  LINK_CLICKS: ["LINK_CLICKS"],
  OFFSITE_CONVERSIONS: ["IMPRESSIONS"],
  POST_ENGAGEMENT: ["POST_ENGAGEMENT"],
  PAGE_LIKES: ["PAGE_LIKES"],
  REACH: ["IMPRESSIONS"],
  THRUPLAY: ["THRUPLAY"],
  VALUE: ["IMPRESSIONS"],
  VISIT_INSTAGRAM_PROFILE: ["IMPRESSIONS"],
};

const billingEventLabels = {
  APP_INSTALLS: "App installs",
  IMPRESSIONS: "Impressions",
  LINK_CLICKS: "Link clicks",
  PAGE_LIKES: "Page likes",
  POST_ENGAGEMENT: "Post engagement",
  THRUPLAY: "ThruPlay",
};

function getOptimizationGoals(objective, buyingType, bidStrategy) {
  const goals = optimizationGoalsByObjective[objective] ?? [];
  const goalsForBuyingType = buyingType === "RESERVED"
    ? goals.filter((goal) => reservedOptimizationGoals.includes(goal))
    : goals;
  return bidStrategy === "LOWEST_COST_WITH_MIN_ROAS"
    ? goalsForBuyingType.filter((goal) => goal === "VALUE")
    : goalsForBuyingType;
}

function defaultAdSetStartTime() {
  const date = new Date(Date.now() + 60 * 60 * 1000);
  date.setMinutes(date.getMinutes() - date.getTimezoneOffset());
  return date.toISOString().slice(0, 16);
}

const createCampaignForm = () => ({
  name: "",
  objective: "OUTCOME_TRAFFIC",
  status: "PAUSED",
  buyingType: "AUCTION",
  specialAdCategories: ["NONE"],
  specialAdCategoryCountry: "IN",
  adSet: {
    name: "",
    dailyBudget: "50000",
    billingEvent: "LINK_CLICKS",
    optimizationGoal: "LINK_CLICKS",
    bidStrategy: "LOWEST_COST_WITHOUT_CAP",
    bidAmount: "",
    roasAverageFloor: "",
    startTime: defaultAdSetStartTime(),
  },
  targeting: {
    ageMin: "18",
    ageMax: "45",
    genders: [],
    locations: "IN",
    interests: "",
    placements: ["facebook", "instagram"],
  },
  creative: {
    pageId: "",
    message: "",
    title: "",
    description: "",
    imageUrl: "",
    link: "",
    callToActionType: "LEARN_MORE",
  },
});

function getErrorMessage(error) {
  return (
    error.response?.data?.detail ||
    error.response?.data?.title ||
    (typeof error.response?.data === "string" ? error.response.data : null) ||
    "Could not reach the API. Check that the backend is running."
  );
}

function getAccountStatus(status) {
  const statuses = {
    1: "Active",
    2: "Disabled",
    3: "Unsettled",
    7: "Pending review",
    8: "Pending settlement",
    9: "In grace period",
    100: "Pending closure",
    101: "Closed",
    201: "Any active",
    202: "Any closed",
  };

  return statuses[status] ?? (status == null ? "Unknown" : `Status ${status}`);
}

function getOAuthNotice() {
  const result = new URLSearchParams(window.location.search).get("metaAds");
  if (result === "connected") {
    return "Meta Ads account connected successfully.";
  }

  if (result === "denied") {
    return "Meta Ads authorization was cancelled.";
  }

  return "";
}

function formatCampaignValue(value) {
  return value ? value.replaceAll("_", " ") : "—";
}

function formatMetric(value, maximumFractionDigits = 0) {
  const number = Number(value);
  return Number.isFinite(number)
    ? number.toLocaleString(undefined, { maximumFractionDigits })
    : "—";
}

function formatSpend(value, currency) {
  if (value == null) {
    return "—";
  }

  return `${currency ? `${currency} ` : ""}${formatMetric(value, 2)}`;
}

function formatBudget(value, currency) {
  if (value == null) {
    return "—";
  }

  if (!currency) {
    return `${formatMetric(value)} subunits`;
  }

  const formatter = new Intl.NumberFormat(undefined, {
    style: "currency",
    currency,
  });
  const fractionDigits = formatter.resolvedOptions().maximumFractionDigits;
  return formatter.format(Number(value) / 10 ** fractionDigits);
}

function formatDateTime(value) {
  if (!value) {
    return "—";
  }

  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString();
}

export default function MetaAds() {
  const [accounts, setAccounts] = useState([]);
  const [selectedAccount, setSelectedAccount] = useState("");
  const [connectionState, setConnectionState] = useState("loading");
  const [disconnecting, setDisconnecting] = useState(false);
  const [pageError, setPageError] = useState("");
  const [notice, setNotice] = useState(getOAuthNotice);
  const [campaignResult, setCampaignResult] = useState(null);
  const [expandedCampaignIds, setExpandedCampaignIds] = useState(() => new Set());
  const [reloadCampaigns, setReloadCampaigns] = useState(0);
  const [reportDatePreset, setReportDatePreset] = useState("last_30d");
  const [reportResult, setReportResult] = useState(null);
  const [reloadReports, setReloadReports] = useState(0);
  const [showCreateForm, setShowCreateForm] = useState(false);
  const [campaignForm, setCampaignForm] = useState(createCampaignForm);
  const [creatingCampaign, setCreatingCampaign] = useState(false);
  const [createCampaignError, setCreateCampaignError] = useState("");
  const [editingCampaign, setEditingCampaign] = useState(null);
  const [editCampaignName, setEditCampaignName] = useState("");
  const [editCampaignStatus, setEditCampaignStatus] = useState("PAUSED");
  const [savingCampaign, setSavingCampaign] = useState(false);
  const [editCampaignError, setEditCampaignError] = useState("");
  const [deletingCampaignId, setDeletingCampaignId] = useState("");

  const applyAccounts = useCallback((response) => {
    const nextAccounts = Array.isArray(response.accounts)
      ? response.accounts
      : [];
    setAccounts(nextAccounts);
    setSelectedAccount((current) =>
      nextAccounts.some((account) => account.id === current)
        ? current
        : (nextAccounts[0]?.id ?? "")
    );
    setConnectionState("connected");
  }, []);

  const handleAccountsError = useCallback((error) => {
    setAccounts([]);
    setSelectedAccount("");

    if (error.response?.status === 409) {
      setConnectionState("disconnected");
    } else {
      setConnectionState("error");
      setPageError(getErrorMessage(error));
    }
  }, []);

  const loadAccounts = useCallback(
    () => getMetaAdsAccounts().then(applyAccounts).catch(handleAccountsError),
    [applyAccounts, handleAccountsError]
  );

  const refreshAccounts = useCallback(() => {
    setConnectionState("loading");
    setPageError("");
    void loadAccounts();
  }, [loadAccounts]);

  const handleDisconnect = async () => {
    const confirmed = window.confirm(
      "Disconnect Meta Ads? This removes the saved access token from this workspace but does not revoke permissions in Meta."
    );
    if (!confirmed) {
      return;
    }

    setDisconnecting(true);
    setPageError("");
    try {
      await disconnectMetaAds();
      setAccounts([]);
      setSelectedAccount("");
      setCampaignResult(null);
      setReportResult(null);
      setConnectionState("disconnected");
      setNotice("Meta Ads account disconnected.");
    } catch (error) {
      setPageError(getErrorMessage(error));
    } finally {
      setDisconnecting(false);
    }
  };

  useEffect(() => {
    if (new URLSearchParams(window.location.search).has("metaAds")) {
      window.history.replaceState({}, "", window.location.pathname);
    }
    loadAccounts();
  }, [loadAccounts]);

  useEffect(() => {
    if (!selectedAccount) {
      return undefined;
    }

    let isCurrent = true;
    getMetaAdsCampaigns(selectedAccount)
      .then((response) => {
        if (isCurrent) {
          setCampaignResult({
            accountId: selectedAccount,
            requestId: reloadCampaigns,
            campaigns: Array.isArray(response.campaigns)
              ? response.campaigns
              : [],
            error: "",
          });
        }
      })
      .catch((error) => {
        if (isCurrent) {
          setCampaignResult({
            accountId: selectedAccount,
            requestId: reloadCampaigns,
            campaigns: [],
            error: getErrorMessage(error),
          });
        }
      });

    return () => {
      isCurrent = false;
    };
  }, [selectedAccount, reloadCampaigns]);

  useEffect(() => {
    if (!selectedAccount) {
      return undefined;
    }

    let isCurrent = true;
    getMetaAdsReports(selectedAccount, reportDatePreset)
      .then((response) => {
        if (isCurrent) {
          setReportResult({
            accountId: selectedAccount,
            datePreset: reportDatePreset,
            requestId: reloadReports,
            insights: Array.isArray(response.insights)
              ? response.insights
              : [],
            error: "",
          });
        }
      })
      .catch((error) => {
        if (isCurrent) {
          setReportResult({
            accountId: selectedAccount,
            datePreset: reportDatePreset,
            requestId: reloadReports,
            insights: [],
            error: getErrorMessage(error),
          });
        }
      });

    return () => {
      isCurrent = false;
    };
  }, [selectedAccount, reportDatePreset, reloadReports]);

  const connected = connectionState === "connected";
  const selectedAccountDetails = accounts.find(
    (account) => account.id === selectedAccount
  );
  const campaignResultIsCurrent =
    campaignResult?.accountId === selectedAccount &&
    campaignResult.requestId === reloadCampaigns;
  const campaigns = campaignResultIsCurrent ? campaignResult.campaigns : [];
  const campaignsError = campaignResultIsCurrent ? campaignResult.error : "";
  const campaignsLoading = Boolean(selectedAccount) && !campaignResultIsCurrent;
  const reportResultIsCurrent =
    reportResult?.accountId === selectedAccount &&
    reportResult.datePreset === reportDatePreset &&
    reportResult.requestId === reloadReports;
  const reports = reportResultIsCurrent ? reportResult.insights : [];
  const reportsError = reportResultIsCurrent ? reportResult.error : "";
  const reportsLoading = Boolean(selectedAccount) && !reportResultIsCurrent;
  const reportTotals = reports.reduce(
    (totals, report) => ({
      impressions: totals.impressions + (Number(report.impressions) || 0),
      clicks: totals.clicks + (Number(report.clicks) || 0),
      spend: totals.spend + (Number(report.spend) || 0),
    }),
    { impressions: 0, clicks: 0, spend: 0 }
  );
  const reportCtr = reportTotals.impressions
    ? (reportTotals.clicks / reportTotals.impressions) * 100
    : 0;
  const availableOptimizationGoals = getOptimizationGoals(
    campaignForm.objective,
    campaignForm.buyingType,
    campaignForm.adSet.bidStrategy
  );
  const availableBillingEvents =
    billingEventsByOptimizationGoal[campaignForm.adSet.optimizationGoal] ?? [
      "IMPRESSIONS",
    ];

  const updateCampaignForm = (key, value) => {
    setCampaignForm((current) => ({ ...current, [key]: value }));
  };

  const updateCampaignObjective = (objective) => {
    setCampaignForm((current) => {
      const buyingType =
        current.buyingType === "RESERVED" &&
          objective !== "OUTCOME_AWARENESS"
          ? "AUCTION"
          : current.buyingType;
      let bidStrategy = current.adSet.bidStrategy;
      let validGoals = getOptimizationGoals(
        objective,
        buyingType,
        bidStrategy
      );
      if (
        validGoals.length === 0 &&
        bidStrategy === "LOWEST_COST_WITH_MIN_ROAS"
      ) {
        bidStrategy = "";
        validGoals = getOptimizationGoals(objective, buyingType, bidStrategy);
      }
      const optimizationGoal = validGoals.includes(
        current.adSet.optimizationGoal
      )
        ? current.adSet.optimizationGoal
        : validGoals[0];
      const billingEvents =
        billingEventsByOptimizationGoal[optimizationGoal] ?? ["IMPRESSIONS"];

      return {
        ...current,
        objective,
        buyingType,
        adSet: {
          ...current.adSet,
          bidStrategy,
          optimizationGoal,
          billingEvent: billingEvents.includes(current.adSet.billingEvent)
            ? current.adSet.billingEvent
            : billingEvents[0],
        },
      };
    });
  };

  const updateBuyingType = (buyingType) => {
    setCampaignForm((current) => {
      let bidStrategy = current.adSet.bidStrategy;
      let validGoals = getOptimizationGoals(
        current.objective,
        buyingType,
        bidStrategy
      );
      if (
        validGoals.length === 0 &&
        bidStrategy === "LOWEST_COST_WITH_MIN_ROAS"
      ) {
        bidStrategy = "";
        validGoals = getOptimizationGoals(
          current.objective,
          buyingType,
          bidStrategy
        );
      }
      if (validGoals.length === 0) {
        return current;
      }

      const optimizationGoal = validGoals.includes(
        current.adSet.optimizationGoal
      )
        ? current.adSet.optimizationGoal
        : validGoals[0];
      const billingEvents =
        billingEventsByOptimizationGoal[optimizationGoal] ?? ["IMPRESSIONS"];

      return {
        ...current,
        buyingType,
        adSet: {
          ...current.adSet,
          bidStrategy,
          optimizationGoal,
          billingEvent: billingEvents.includes(current.adSet.billingEvent)
            ? current.adSet.billingEvent
            : billingEvents[0],
        },
      };
    });
  };

  const updateNestedCampaignForm = (section, key, value) => {
    setCampaignForm((current) => ({
      ...current,
      [section]: { ...current[section], [key]: value },
    }));
  };

  const updateOptimizationGoal = (value) => {
    if (!availableOptimizationGoals.includes(value)) {
      return;
    }

    const compatibleBillingEvents =
      billingEventsByOptimizationGoal[value] ?? ["IMPRESSIONS"];
    setCampaignForm((current) => ({
      ...current,
      adSet: {
        ...current.adSet,
        optimizationGoal: value,
        billingEvent: compatibleBillingEvents.includes(
          current.adSet.billingEvent
        )
          ? current.adSet.billingEvent
          : compatibleBillingEvents[0],
      },
    }));
  };

  const updateBidStrategy = (bidStrategy) => {
    if (
      bidStrategy === "LOWEST_COST_WITH_MIN_ROAS" &&
      !availableOptimizationGoals.includes("VALUE")
    ) {
      return;
    }

    const optimizationGoal =
      bidStrategy === "LOWEST_COST_WITH_MIN_ROAS" &&
        availableOptimizationGoals.includes("VALUE")
        ? "VALUE"
        : campaignForm.adSet.optimizationGoal;
    const compatibleBillingEvents =
      billingEventsByOptimizationGoal[optimizationGoal] ?? ["IMPRESSIONS"];

    setCampaignForm((current) => ({
      ...current,
      adSet: {
        ...current.adSet,
        bidStrategy,
        optimizationGoal,
        billingEvent: compatibleBillingEvents.includes(
          current.adSet.billingEvent
        )
          ? current.adSet.billingEvent
          : compatibleBillingEvents[0],
      },
    }));
  };

  const toggleCampaignDetails = (campaignId) => {
    setExpandedCampaignIds((current) => {
      const next = new Set(current);
      if (next.has(campaignId)) {
        next.delete(campaignId);
      } else {
        next.add(campaignId);
      }
      return next;
    });
  };

  const toggleSpecialAdCategory = (category) => {
    setCampaignForm((current) => ({
      ...current,
      specialAdCategories: current.specialAdCategories.includes(category)
        ? current.specialAdCategories.filter((item) => item !== category)
        : category === "NONE"
          ? ["NONE"]
          : [
            ...current.specialAdCategories.filter((item) => item !== "NONE"),
            category,
          ],
    }));
  };

  const toggleTargetingValue = (key, value) => {
    setCampaignForm((current) => {
      const values = current.targeting[key];
      return {
        ...current,
        targeting: {
          ...current.targeting,
          [key]: values.includes(value)
            ? values.filter((item) => item !== value)
            : [...values, value],
        },
      };
    });
  };

  const submitCampaign = async (event) => {
    event.preventDefault();
    setCreatingCampaign(true);
    setCreateCampaignError("");
    const specialAdCategoryCountry = campaignForm.specialAdCategories.includes(
      "NONE"
    )
      ? undefined
      : campaignForm.specialAdCategoryCountry
        .split(",")
        .map((country) => country.trim().toUpperCase())
        .filter(Boolean);
    const requiresBidAmount =
      campaignForm.adSet.bidStrategy === "LOWEST_COST_WITH_BID_CAP" ||
      campaignForm.adSet.bidStrategy === "COST_CAP" ||
      campaignForm.adSet.optimizationGoal === "REACH" ||
      campaignForm.buyingType === "RESERVED";
    const usesMinimumRoas =
      campaignForm.adSet.bidStrategy === "LOWEST_COST_WITH_MIN_ROAS";

    try {
      const campaign = await createMetaAdsCampaign({
        accountId: selectedAccount,
        name: campaignForm.name.trim(),
        objective: campaignForm.objective,
        status: campaignForm.status,
        buyingType: campaignForm.buyingType,
        specialAdCategories: campaignForm.specialAdCategories,
        specialAdCategoryCountry: specialAdCategoryCountry?.length
          ? specialAdCategoryCountry
          : undefined,
        adSet: {
          name: campaignForm.adSet.name.trim(),
          dailyBudget: Number(campaignForm.adSet.dailyBudget),
          billingEvent: campaignForm.adSet.billingEvent,
          optimizationGoal: campaignForm.adSet.optimizationGoal,
          bidStrategy: campaignForm.adSet.bidStrategy || undefined,
          bidAmount: requiresBidAmount && campaignForm.adSet.bidAmount
            ? Number(campaignForm.adSet.bidAmount)
            : undefined,
          roasAverageFloor: usesMinimumRoas &&
            campaignForm.adSet.roasAverageFloor
            ? Number(campaignForm.adSet.roasAverageFloor)
            : undefined,
          startTime: new Date(campaignForm.adSet.startTime).toISOString(),
          targeting: {
            ageMin: Number(campaignForm.targeting.ageMin),
            ageMax: Number(campaignForm.targeting.ageMax),
            genders: campaignForm.targeting.genders,
            locations: campaignForm.targeting.locations
              .split(",")
              .map((location) => location.trim().toUpperCase())
              .filter(Boolean),
            interests: campaignForm.targeting.interests
              .split(",")
              .map((interest) => interest.trim())
              .filter(Boolean),
            placements: campaignForm.targeting.placements,
          },
        },
        creative: {
          ...campaignForm.creative,
          pageId: campaignForm.creative.pageId.trim(),
          message: campaignForm.creative.message.trim(),
          title: campaignForm.creative.title.trim(),
          description: campaignForm.creative.description.trim() || null,
          imageUrl: campaignForm.creative.imageUrl.trim(),
          link: campaignForm.creative.link.trim(),
        },
      });
      setNotice(
        `Campaign, ad set, creative, and paused ad created successfully (campaign ID ${campaign.id}, ad ID ${campaign.adId}).`
      );
      setCampaignForm(createCampaignForm());
      setShowCreateForm(false);
      setReloadCampaigns((current) => current + 1);
    } catch (error) {
      setCreateCampaignError(getErrorMessage(error));
      setReloadCampaigns((current) => current + 1);
    } finally {
      setCreatingCampaign(false);
    }
  };

  const startEditingCampaign = (campaign) => {
    setEditingCampaign(campaign);
    setEditCampaignName(campaign.name || "");
    setEditCampaignStatus(campaign.status || "PAUSED");
    setEditCampaignError("");
  };

  const closeCampaignEditor = () => {
    if (!savingCampaign) {
      setEditingCampaign(null);
      setEditCampaignError("");
    }
  };

  const submitCampaignUpdate = async (event) => {
    event.preventDefault();
    const updates = {};
    const name = editCampaignName.trim();

    if (name !== (editingCampaign.name || "")) {
      updates.name = name;
    }
    if (editCampaignStatus !== (editingCampaign.status || "PAUSED")) {
      updates.status = editCampaignStatus;
    }
    if (Object.keys(updates).length === 0) {
      setEditCampaignError("Change the campaign name or status before saving.");
      return;
    }

    setSavingCampaign(true);
    setEditCampaignError("");
    try {
      await updateMetaAdsCampaign(editingCampaign.id, updates);
      setEditingCampaign(null);
      setNotice("Campaign updated successfully.");
      setReloadCampaigns((current) => current + 1);
    } catch (error) {
      setEditCampaignError(getErrorMessage(error));
    } finally {
      setSavingCampaign(false);
    }
  };

  const deleteCampaign = async (campaign) => {
    const name = campaign.name || "Untitled campaign";
    const confirmed = window.confirm(
      `Delete "${name}" (ID ${campaign.id})? This action cannot be undone.`
    );
    if (!confirmed) {
      return;
    }

    setDeletingCampaignId(campaign.id);
    setPageError("");
    try {
      await deleteMetaAdsCampaign(campaign.id);
      setNotice(`Campaign "${name}" deleted successfully.`);
      setExpandedCampaignIds((current) => {
        const next = new Set(current);
        next.delete(campaign.id);
        return next;
      });
      setReloadCampaigns((current) => current + 1);
    } catch (error) {
      setPageError(getErrorMessage(error));
    } finally {
      setDeletingCampaignId("");
    }
  };

  return (
    <div className="google-ads-dashboard">
      <header className="campaign-header google-dashboard-header">
        <div>
          <span className="campaign-eyebrow">META ADS · LIVE ACCOUNT</span>
          <h1>Ad accounts</h1>
          <p className="campaign-subtitle">
            Connect Meta to view the Facebook and Instagram ad accounts you can access.
          </p>
        </div>
        <div className="google-dashboard-actions">
          <a className="google-primary-button" href={getMetaAdsConnectUrl()}>
            {connected ? "Reconnect account" : "Connect Meta Ads"}
          </a>
          <button
            className="google-secondary-button"
            type="button"
            onClick={refreshAccounts}
            disabled={connectionState === "loading" || disconnecting}
          >
            {connectionState === "loading"
              ? "Checking..."
              : disconnecting
                ? "Disconnecting..."
                : "Refresh"}
          </button>
          {(connected || connectionState === "error") && (
            <button
              className="google-secondary-button meta-disconnect-button"
              type="button"
              onClick={handleDisconnect}
              disabled={disconnecting}
            >
              {disconnecting ? "Disconnecting..." : "Disconnect"}
            </button>
          )}
        </div>
      </header>

      {notice && (
        <div className="google-notice" role="status">
          <span>{notice}</span>
          <button
            type="button"
            onClick={() => setNotice("")}
            aria-label="Dismiss"
          >
            ×
          </button>
        </div>
      )}
      {pageError && (
        <div className="google-error" role="alert">
          {pageError}
        </div>
      )}

      <section className="google-summary-grid" aria-label="Meta Ads summary">
        <article className="google-summary-card">
          <span className="google-summary-label">CONNECTION</span>
          <strong className={`google-connection-state state-${connectionState}`}>
            <span className="google-connection-dot" />
            {connectionState === "loading"
              ? "Checking"
              : connected
                ? "Connected"
                : connectionState === "disconnected"
                  ? "Not connected"
                  : "Unavailable"}
          </strong>
        </article>
        <article className="google-summary-card">
          <span className="google-summary-label">ACCESSIBLE AD ACCOUNTS</span>
          <strong>{connected ? accounts.length : "—"}</strong>
        </article>
        <article className="google-summary-card">
          <span className="google-summary-label">CAMPAIGNS IN ACCOUNT</span>
          <strong>
            {selectedAccount
              ? (campaignResultIsCurrent && !campaignsError
                ? campaigns.length
                : "—")
              : "—"}
          </strong>
        </article>
      </section>

      <section className="google-account-card">
        <div className="google-section-heading">
          <div>
            <span className="google-section-kicker">ACCOUNT</span>
            <h2>Choose an ad account</h2>
          </div>
          {connected && accounts.length > 0 && (
            <label className="google-account-picker">
              <span className="visually-hidden">Meta Ads account</span>
              <select
                className="google-input"
                value={selectedAccount}
                onChange={(event) => setSelectedAccount(event.target.value)}
                disabled={creatingCampaign}
              >
                {accounts.map((account) => (
                  <option key={account.id} value={account.id}>
                    {account.name || account.id}
                  </option>
                ))}
              </select>
            </label>
          )}
        </div>

        {connectionState === "loading" && (
          <p className="google-muted-copy" role="status">
            Checking the Meta Ads connection…
          </p>
        )}
        {connectionState === "disconnected" && (
          <p className="google-muted-copy">
            Connect a Meta account to load accessible ad accounts.
          </p>
        )}
        {connected && accounts.length === 0 && (
          <p className="google-muted-copy">
            Connected, but Meta returned no accessible ad accounts.
          </p>
        )}
        {selectedAccountDetails && (
          <div className="google-account-details meta-account-details">
            <span>
              Selected account
              <strong>{selectedAccountDetails.name || selectedAccountDetails.id}</strong>
            </span>
            <span>
              Account ID
              <strong>
                {selectedAccountDetails.accountId || selectedAccountDetails.id}
              </strong>
            </span>
            <span>
              Currency
              <strong>{selectedAccountDetails.currency || "—"}</strong>
            </span>
            <span>
              Time zone
              <strong>{selectedAccountDetails.timeZoneName || "—"}</strong>
            </span>
            <span>
              Status
              <strong>{getAccountStatus(selectedAccountDetails.accountStatus)}</strong>
            </span>
          </div>
        )}
      </section>

      <section className="google-campaign-card">
        <div className="google-section-heading">
          <div>
            <span className="google-section-kicker">META ADS ACCOUNT</span>
            <h2>Campaigns</h2>
          </div>
          <div className="google-dashboard-actions">
            {selectedAccount && (
              <>
                <button
                  className="google-secondary-button"
                  type="button"
                  onClick={() => setReloadCampaigns((current) => current + 1)}
                  disabled={campaignsLoading}
                >
                  {campaignsLoading ? "Loading..." : "Refresh campaigns"}
                </button>
                <button
                  className="google-primary-button"
                  type="button"
                  disabled={creatingCampaign}
                  onClick={() => {
                    setCreateCampaignError("");
                    setShowCreateForm((current) => !current);
                  }}
                >
                  {showCreateForm ? "Cancel" : "Create campaign"}
                </button>
              </>
            )}
          </div>
        </div>

        {!selectedAccount ? (
          <div className="google-empty-state">
            <strong>Connect and select an account</strong>
            <span>Your Meta Ads campaigns will appear here.</span>
          </div>
        ) : campaignsError ? (
          <div className="google-error google-table-message" role="alert">
            {campaignsError}
          </div>
        ) : campaignsLoading ? (
          <div className="google-table-message google-muted-copy" role="status">
            Loading campaigns…
          </div>
        ) : campaigns.length === 0 ? (
          <div className="google-empty-state">
            <strong>No campaigns found</strong>
            <span>This Meta Ads account has no campaigns.</span>
          </div>
        ) : (
          <div className="google-live-table-wrap">
            <table className="campaign-table google-live-table">
              <thead>
                <tr>
                  <th>Campaign</th>
                  <th>Objective</th>
                  <th>Status</th>
                  <th>Created</th>
                  <th><span className="visually-hidden">Actions</span></th>
                </tr>
              </thead>
              <tbody>
                {campaigns.map((campaign) => {
                  const status = campaign.effectiveStatus || campaign.status;
                  const isExpanded = expandedCampaignIds.has(campaign.id);
                  const adSets = Array.isArray(campaign.adSets)
                    ? campaign.adSets
                    : [];
                  return (
                    <Fragment key={campaign.id}>
                      <tr>
                        <td>
                          <strong className="google-live-campaign-name">
                            {campaign.name || "Untitled campaign"}
                          </strong>
                          <span className="google-campaign-id">ID {campaign.id}</span>
                        </td>
                        <td>{formatCampaignValue(campaign.objective)}</td>
                        <td>
                          <span
                            className={`campaign-status status-${(status || "unknown").toLowerCase()}`}
                          >
                            {formatCampaignValue(status)}
                          </span>
                        </td>
                        <td>{campaign.createdTime?.split("T")[0] || "—"}</td>
                        <td>
                          <div className="meta-campaign-row-actions">
                            <button
                              type="button"
                              className="google-text-button"
                              aria-expanded={isExpanded}
                              onClick={() => toggleCampaignDetails(campaign.id)}
                            >
                              {isExpanded ? "Hide details" : "View details"}
                            </button>
                            <button
                              type="button"
                              className="google-text-button"
                              onClick={() => startEditingCampaign(campaign)}
                              disabled={savingCampaign}
                            >
                              Edit
                            </button>
                            <button
                              type="button"
                              className="google-text-button meta-delete-button"
                              onClick={() => deleteCampaign(campaign)}
                              disabled={Boolean(deletingCampaignId)}
                            >
                              {deletingCampaignId === campaign.id
                                ? "Deleting..."
                                : "Delete"}
                            </button>
                          </div>
                        </td>
                      </tr>
                      {isExpanded && (
                        <tr className="meta-campaign-details-row">
                          <td colSpan="5">
                            <div className="meta-campaign-details">
                              <h3>Campaign settings</h3>
                              <div className="meta-detail-grid">
                                <div><span>Objective</span><strong>{formatCampaignValue(campaign.objective)}</strong></div>
                                <div><span>Status</span><strong>{formatCampaignValue(campaign.status)}</strong></div>
                                <div><span>Effective status</span><strong>{formatCampaignValue(campaign.effectiveStatus)}</strong></div>
                                <div><span>Buying type</span><strong>{formatCampaignValue(campaign.buyingType)}</strong></div>
                                <div><span>Bid strategy</span><strong>{formatCampaignValue(campaign.bidStrategy)}</strong></div>
                                <div><span>Daily budget</span><strong>{formatBudget(campaign.dailyBudget, selectedAccountDetails?.currency)}</strong></div>
                                <div><span>Lifetime budget</span><strong>{formatBudget(campaign.lifetimeBudget, selectedAccountDetails?.currency)}</strong></div>
                                <div><span>Spend cap</span><strong>{formatBudget(campaign.spendCap, selectedAccountDetails?.currency)}</strong></div>
                                <div><span>Start time</span><strong>{formatDateTime(campaign.startTime)}</strong></div>
                                <div><span>Stop time</span><strong>{formatDateTime(campaign.stopTime)}</strong></div>
                                <div><span>Special ad category country</span><strong>{campaign.specialAdCategoryCountry?.join(", ") || "—"}</strong></div>
                                <div><span>Ad set budget sharing</span><strong>{campaign.isAdSetBudgetSharingEnabled == null ? "—" : campaign.isAdSetBudgetSharingEnabled ? "Enabled" : "Disabled"}</strong></div>
                                <div><span>Special ad categories</span><strong>{campaign.specialAdCategories?.map(formatCampaignValue).join(", ") || "—"}</strong></div>
                              </div>
                              <h3>Ad sets</h3>
                              {adSets.length === 0 ? (
                                <p className="meta-detail-empty">
                                  No ad sets were returned for this campaign. The campaign may have been created before ad set creation failed.
                                </p>
                              ) : (
                                adSets.map((adSet) => (
                                  <section className="meta-ad-set-details" key={adSet.id}>
                                    <h4>{adSet.name || "Untitled ad set"} <span>ID {adSet.id}</span></h4>
                                    <div className="meta-detail-grid">
                                      <div><span>Status</span><strong>{formatCampaignValue(adSet.status)}</strong></div>
                                      <div><span>Daily budget</span><strong>{formatBudget(adSet.dailyBudget, selectedAccountDetails?.currency)}</strong></div>
                                      <div><span>Lifetime budget</span><strong>{formatBudget(adSet.lifetimeBudget, selectedAccountDetails?.currency)}</strong></div>
                                      <div><span>Billing event</span><strong>{formatCampaignValue(adSet.billingEvent)}</strong></div>
                                      <div><span>Optimization goal</span><strong>{formatCampaignValue(adSet.optimizationGoal)}</strong></div>
                                      <div><span>Bid strategy</span><strong>{formatCampaignValue(adSet.bidStrategy)}</strong></div>
                                      <div><span>Bid amount</span><strong>{formatBudget(adSet.bidAmount, selectedAccountDetails?.currency)}</strong></div>
                                      <div><span>Start time</span><strong>{formatDateTime(adSet.startTime)}</strong></div>
                                      <div><span>End time</span><strong>{formatDateTime(adSet.endTime)}</strong></div>
                                    </div>
                                    <h5>Targeting</h5>
                                    <div className="meta-detail-grid">
                                      <div><span>Age range</span><strong>{adSet.targeting?.ageMin ?? "—"}–{adSet.targeting?.ageMax ?? "—"}</strong></div>
                                      <div><span>Genders</span><strong>{adSet.targeting?.genders?.map((gender) => gender === 1 ? "Male" : gender === 2 ? "Female" : gender).join(", ") || "All"}</strong></div>
                                      <div><span>Locations</span><strong>{adSet.targeting?.locations?.join(", ") || "—"}</strong></div>
                                      <div><span>Interests</span><strong>{adSet.targeting?.interests?.join(", ") || "—"}</strong></div>
                                      <div><span>Placements</span><strong>{adSet.targeting?.placements?.map(formatCampaignValue).join(", ") || "—"}</strong></div>
                                    </div>
                                    <h5>Ads and creatives</h5>
                                    {Array.isArray(adSet.ads) && adSet.ads.length > 0 ? (
                                      adSet.ads.map((ad) => (
                                        <div className="meta-ad-details" key={ad.id}>
                                          <h6>{ad.name || "Untitled ad"} <span>ID {ad.id}</span></h6>
                                          <div className="meta-detail-grid">
                                            <div><span>Status</span><strong>{formatCampaignValue(ad.status)}</strong></div>
                                            <div><span>Creative ID</span><strong>{ad.creative?.id || "—"}</strong></div>
                                            <div><span>Creative name</span><strong>{ad.creative?.name || "—"}</strong></div>
                                            <div><span>Page ID</span><strong>{ad.creative?.pageId || "—"}</strong></div>
                                            <div><span>Message</span><strong>{ad.creative?.message || "—"}</strong></div>
                                            <div><span>Title</span><strong>{ad.creative?.title || "—"}</strong></div>
                                            <div><span>Description</span><strong>{ad.creative?.description || "—"}</strong></div>
                                            <div><span>Image URL</span><strong>{ad.creative?.imageUrl || "—"}</strong></div>
                                            <div><span>Destination link</span><strong>{ad.creative?.link || "—"}</strong></div>
                                            <div><span>Call to action</span><strong>{formatCampaignValue(ad.creative?.callToActionType)}</strong></div>
                                          </div>
                                        </div>
                                      ))
                                    ) : (
                                      <p className="meta-detail-empty">No ads were returned for this ad set.</p>
                                    )}
                                  </section>
                                ))
                              )}
                            </div>
                          </td>
                        </tr>
                      )}
                    </Fragment>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </section>

      <section className="google-campaign-card">
        <div className="google-section-heading">
          <div>
            <span className="google-section-kicker">PERFORMANCE</span>
            <h2>Campaign insights</h2>
          </div>
          <div className="google-dashboard-actions meta-report-controls">
            <label className="google-account-picker">
              <span className="visually-hidden">Reporting period</span>
              <select
                className="google-input"
                value={reportDatePreset}
                onChange={(event) => setReportDatePreset(event.target.value)}
                disabled={!selectedAccount}
              >
                {reportPeriods.map((period) => (
                  <option key={period.value} value={period.value}>
                    {period.label}
                  </option>
                ))}
              </select>
            </label>
            <button
              className="google-secondary-button"
              type="button"
              onClick={() => setReloadReports((current) => current + 1)}
              disabled={!selectedAccount || reportsLoading}
            >
              {reportsLoading ? "Loading..." : "Refresh insights"}
            </button>
          </div>
        </div>

        {!selectedAccount ? (
          <div className="google-empty-state">
            <strong>Connect and select an account</strong>
            <span>Campaign performance metrics will appear here.</span>
          </div>
        ) : reportsError ? (
          <div className="google-error google-table-message" role="alert">
            {reportsError}
          </div>
        ) : reportsLoading ? (
          <div className="google-table-message google-muted-copy" role="status">
            Loading campaign insights…
          </div>
        ) : reports.length === 0 ? (
          <div className="google-empty-state">
            <strong>No campaign insights found</strong>
            <span>
              Meta returned no delivery data for this account and reporting period.
            </span>
          </div>
        ) : (
          <>
            <div className="meta-insights-summary">
              <article className="meta-insight-card">
                <span>SPEND</span>
                <strong>
                  {formatSpend(reportTotals.spend, selectedAccountDetails?.currency)}
                </strong>
              </article>
              <article className="meta-insight-card">
                <span>IMPRESSIONS</span>
                <strong>{formatMetric(reportTotals.impressions)}</strong>
              </article>
              <article className="meta-insight-card">
                <span>CLICKS</span>
                <strong>{formatMetric(reportTotals.clicks)}</strong>
              </article>
              <article className="meta-insight-card">
                <span>OVERALL CTR</span>
                <strong>{formatMetric(reportCtr, 2)}%</strong>
              </article>
            </div>
            <div className="google-live-table-wrap">
              <table className="campaign-table google-live-table meta-insights-table">
                <thead>
                  <tr>
                    <th>Campaign</th>
                    <th>Impressions</th>
                    <th>Reach</th>
                    <th>Clicks</th>
                    <th>Spend</th>
                    <th>CPC</th>
                    <th>CTR</th>
                    <th>Frequency</th>
                  </tr>
                </thead>
                <tbody>
                  {reports.map((report) => (
                    <tr key={report.campaignId}>
                      <td>
                        <strong className="google-live-campaign-name">
                          {report.campaignName || "Untitled campaign"}
                        </strong>
                        <span className="google-campaign-id">
                          ID {report.campaignId}
                        </span>
                      </td>
                      <td>{formatMetric(report.impressions)}</td>
                      <td>{formatMetric(report.reach)}</td>
                      <td>{formatMetric(report.clicks)}</td>
                      <td>
                        {formatSpend(report.spend, selectedAccountDetails?.currency)}
                      </td>
                      <td>
                        {formatSpend(
                          report.costPerClick,
                          selectedAccountDetails?.currency
                        )}
                      </td>
                      <td>
                        {report.clickThroughRate == null
                          ? "—"
                          : `${formatMetric(report.clickThroughRate, 2)}%`}
                      </td>
                      <td>{formatMetric(report.frequency, 2)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </>
        )}
      </section>

      {showCreateForm && selectedAccount && (
        <section className="google-account-card">
          <div className="google-section-heading">
            <div>
              <span className="google-section-kicker">NEW CAMPAIGN</span>
              <h2>Create a campaign</h2>
            </div>
          </div>
          <form className="google-edit-form" onSubmit={submitCampaign}>
            <div className="meta-create-section">
              <h3>Campaign</h3>
              <label className="form-field">
                <span>Campaign name</span>
                <input
                  className="google-input"
                  value={campaignForm.name}
                  onChange={(event) =>
                    updateCampaignForm("name", event.target.value)
                  }
                  maxLength={255}
                  required
                />
              </label>
              <label className="form-field">
                <span>Objective</span>
                <select
                  className="google-input"
                  value={campaignForm.objective}
                  onChange={(event) =>
                    updateCampaignObjective(event.target.value)
                  }
                >
                  {objectives.map((objective) => (
                    <option
                      key={objective.value}
                      value={objective.value}
                      disabled={
                        campaignForm.buyingType === "RESERVED" &&
                        objective.value !== "OUTCOME_AWARENESS"
                      }
                    >
                      {objective.label}
                    </option>
                  ))}
                </select>
              </label>
              <label className="form-field">
                <span>Buying type</span>
                <select
                  className="google-input"
                  value={campaignForm.buyingType}
                  onChange={(event) =>
                    updateBuyingType(event.target.value)
                  }
                >
                  <option value="AUCTION">Auction</option>
                  <option
                    value="RESERVED"
                    disabled={campaignForm.objective !== "OUTCOME_AWARENESS"}
                  >
                    Reserved (awareness only)
                  </option>
                </select>
                {campaignForm.buyingType === "RESERVED" && (
                  <small>
                    Reserved buying supports awareness campaigns with reach,
                    impressions, or ad recall lift goals.
                  </small>
                )}
              </label>
              <label className="form-field">
                <span>Status</span>
                <input className="google-input" value="Paused" readOnly />
                <small>
                  The campaign, ad set, and ad are created paused.
                </small>
              </label>
              <fieldset className="form-field meta-category-fieldset">
                <legend>Special ad categories</legend>
                <p className="google-muted-copy">
                  Select every category that applies. “No special ad category”
                  cannot be combined with another category.
                </p>
                <div className="meta-category-options">
                  {specialAdCategories.map((category) => (
                    <label key={category.value}>
                      <input
                        type="checkbox"
                        checked={campaignForm.specialAdCategories.includes(
                          category.value
                        )}
                        onChange={() => toggleSpecialAdCategory(category.value)}
                      />
                      <span>{category.label}</span>
                    </label>
                  ))}
                </div>
              </fieldset>
              {!campaignForm.specialAdCategories.includes("NONE") && (
                <label className="form-field">
                  <span>Special ad category countries</span>
                  <input
                    className="google-input"
                    value={campaignForm.specialAdCategoryCountry}
                    onChange={(event) =>
                      updateCampaignForm(
                        "specialAdCategoryCountry",
                        event.target.value
                      )
                    }
                    placeholder="IN, US"
                  />
                  <small>
                    Enter comma-separated ISO country codes when applicable.
                  </small>
                </label>
              )}
            </div>

            <div className="meta-create-section">
              <h3>Ad set</h3>
              <label className="form-field">
                <span>Ad set name</span>
                <input
                  className="google-input"
                  value={campaignForm.adSet.name}
                  onChange={(event) =>
                    updateNestedCampaignForm(
                      "adSet",
                      "name",
                      event.target.value
                    )
                  }
                  maxLength={255}
                  required
                />
              </label>
              <label className="form-field">
                <span>Daily budget (currency subunits)</span>
                <input
                  className="google-input"
                  type="number"
                  min="1"
                  step="1"
                  value={campaignForm.adSet.dailyBudget}
                  onChange={(event) =>
                    updateNestedCampaignForm(
                      "adSet",
                      "dailyBudget",
                      event.target.value
                    )
                  }
                  required
                />
                <small>
                  For example, 50000 is 500.00 in a currency with 100 subunits
                  per unit.
                </small>
              </label>
              <label className="form-field">
                <span>Billing event</span>
                <select
                  className="google-input"
                  value={campaignForm.adSet.billingEvent}
                  onChange={(event) =>
                    updateNestedCampaignForm(
                      "adSet",
                      "billingEvent",
                      event.target.value
                    )
                  }
                >
                  {availableBillingEvents.map((billingEvent) => (
                    <option key={billingEvent} value={billingEvent}>
                      {billingEventLabels[billingEvent] || billingEvent}
                    </option>
                  ))}
                </select>
                <small>
                  Billing events are limited to those compatible with the selected
                  optimization goal.
                </small>
              </label>
              <label className="form-field">
                <span>Optimization goal</span>
                <select
                  className="google-input"
                  value={campaignForm.adSet.optimizationGoal}
                  onChange={(event) => updateOptimizationGoal(event.target.value)}
                >
                  {availableOptimizationGoals.map((goal) => (
                    <option key={goal} value={goal}>
                      {optimizationGoalOptions.find(
                        (option) => option.value === goal
                      )?.label ?? goal}
                    </option>
                  ))}
                </select>
                <small>
                  Goals are filtered to those compatible with this campaign
                  objective and buying type.
                </small>
              </label>
              <label className="form-field">
                <span>Bid strategy</span>
                <select
                  className="google-input"
                  value={campaignForm.adSet.bidStrategy}
                  onChange={(event) => updateBidStrategy(event.target.value)}
                >
                  <option value="LOWEST_COST_WITHOUT_CAP">
                    Meta default
                  </option>
                  <option value="LOWEST_COST_WITHOUT_CAP">
                    Lowest cost without cap
                  </option>
                  <option value="LOWEST_COST_WITH_BID_CAP">
                    Lowest cost with bid cap
                  </option>
                  <option value="COST_CAP">Cost cap</option>
                  <option
                    value="LOWEST_COST_WITH_MIN_ROAS"
                    disabled={
                      !getOptimizationGoals(
                        campaignForm.objective,
                        campaignForm.buyingType
                      ).includes("VALUE")
                    }
                  >
                    Lowest cost with minimum ROAS
                  </option>
                </select>
              </label>
              {(
                campaignForm.adSet.bidStrategy ===
                "LOWEST_COST_WITH_BID_CAP" ||
                campaignForm.adSet.bidStrategy === "COST_CAP" ||
                campaignForm.adSet.optimizationGoal === "REACH" ||
                campaignForm.buyingType === "RESERVED"
              ) && (
                  <label className="form-field">
                    <span>Bid amount</span>
                    <input
                      className="google-input"
                      type="number"
                      min="1"
                      step="1"
                      value={campaignForm.adSet.bidAmount}
                      onChange={(event) =>
                        updateNestedCampaignForm(
                          "adSet",
                          "bidAmount",
                          event.target.value
                        )
                      }
                      required
                    />
                    <small>
                      Required for reach optimization, reserved buying, and bid
                      or cost cap strategies.
                    </small>
                  </label>
                )}
              {campaignForm.adSet.bidStrategy ===
                "LOWEST_COST_WITH_MIN_ROAS" && (
                  <label className="form-field">
                    <span>ROAS average floor</span>
                    <input
                      className="google-input"
                      type="number"
                      min="0.0001"
                      step="0.0001"
                      value={campaignForm.adSet.roasAverageFloor}
                      onChange={(event) =>
                        updateNestedCampaignForm(
                          "adSet",
                          "roasAverageFloor",
                          event.target.value
                        )
                      }
                      required
                    />
                    <small>
                      Enter a ROAS multiplier; for example, 2.0 means 2x. This is
                      converted to Meta’s required scaled value automatically.
                    </small>
                  </label>
                )}
              <label className="form-field">
                <span>Start time</span>
                <input
                  className="google-input"
                  type="datetime-local"
                  value={campaignForm.adSet.startTime}
                  onChange={(event) =>
                    updateNestedCampaignForm(
                      "adSet",
                      "startTime",
                      event.target.value
                    )
                  }
                  required
                />
                <small>
                  Interpreted in your browser’s local time and sent to Meta as
                  an ISO 8601 timestamp.
                </small>
              </label>
            </div>

            <div className="meta-create-section">
              <h3>Audience and placements</h3>
              <div className="form-grid">
                <label className="form-field">
                  <span>Minimum age</span>
                  <input
                    className="google-input"
                    type="number"
                    min="18"
                    max="65"
                    value={campaignForm.targeting.ageMin}
                    onChange={(event) =>
                      updateNestedCampaignForm(
                        "targeting",
                        "ageMin",
                        event.target.value
                      )
                    }
                    required
                  />
                </label>
                <label className="form-field">
                  <span>Maximum age</span>
                  <input
                    className="google-input"
                    type="number"
                    min="18"
                    max="65"
                    value={campaignForm.targeting.ageMax}
                    onChange={(event) =>
                      updateNestedCampaignForm(
                        "targeting",
                        "ageMax",
                        event.target.value
                      )
                    }
                    required
                  />
                </label>
              </div>
              <label className="form-field">
                <span>Target countries</span>
                <input
                  className="google-input"
                  value={campaignForm.targeting.locations}
                  onChange={(event) =>
                    updateNestedCampaignForm(
                      "targeting",
                      "locations",
                      event.target.value
                    )
                  }
                  placeholder="IN, US"
                  required
                />
                <small>
                  Enter comma-separated ISO country codes, such as IN for India.
                </small>
              </label>
              <fieldset className="form-field meta-category-fieldset">
                <legend>Genders</legend>
                <p className="google-muted-copy">
                  Leave both unchecked to include all genders.
                </p>
                <div className="meta-category-options">
                  {[{ value: 1, label: "Male" }, { value: 2, label: "Female" }].map(
                    (gender) => (
                      <label key={gender.value}>
                        <input
                          type="checkbox"
                          checked={campaignForm.targeting.genders.includes(
                            gender.value
                          )}
                          onChange={() =>
                            toggleTargetingValue("genders", gender.value)
                          }
                        />
                        <span>{gender.label}</span>
                      </label>
                    )
                  )}
                </div>
              </fieldset>
              <label className="form-field">
                <span>Interest IDs (optional)</span>
                <input
                  className="google-input"
                  value={campaignForm.targeting.interests}
                  onChange={(event) =>
                    updateNestedCampaignForm(
                      "targeting",
                      "interests",
                      event.target.value
                    )
                  }
                  placeholder="Meta interest IDs, comma separated"
                />
                <small>
                  Meta requires interest IDs, not interest names.
                </small>
              </label>
              <fieldset className="form-field meta-category-fieldset">
                <legend>Placements</legend>
                <div className="meta-category-options">
                  {placements.map((placement) => (
                    <label key={placement.value}>
                      <input
                        type="checkbox"
                        checked={campaignForm.targeting.placements.includes(
                          placement.value
                        )}
                        onChange={() =>
                          toggleTargetingValue(
                            "placements",
                            placement.value
                          )
                        }
                      />
                      <span>{placement.label}</span>
                    </label>
                  ))}
                </div>
              </fieldset>
            </div>

            <div className="meta-create-section">
              <h3>Ad creative</h3>
              <label className="form-field">
                <span>Facebook Page ID</span>
                <input
                  className="google-input"
                  value={campaignForm.creative.pageId}
                  onChange={(event) =>
                    updateNestedCampaignForm(
                      "creative",
                      "pageId",
                      event.target.value
                    )
                  }
                  required
                />
              </label>
              <label className="form-field">
                <span>Primary text</span>
                <textarea
                  className="google-input"
                  value={campaignForm.creative.message}
                  onChange={(event) =>
                    updateNestedCampaignForm(
                      "creative",
                      "message",
                      event.target.value
                    )
                  }
                  maxLength={5000}
                  rows={3}
                  required
                />
              </label>
              <label className="form-field">
                <span>Headline</span>
                <input
                  className="google-input"
                  value={campaignForm.creative.title}
                  onChange={(event) =>
                    updateNestedCampaignForm(
                      "creative",
                      "title",
                      event.target.value
                    )
                  }
                  maxLength={255}
                  required
                />
              </label>
              <label className="form-field">
                <span>Description (optional)</span>
                <input
                  className="google-input"
                  value={campaignForm.creative.description}
                  onChange={(event) =>
                    updateNestedCampaignForm(
                      "creative",
                      "description",
                      event.target.value
                    )
                  }
                  maxLength={1000}
                />
              </label>
              <label className="form-field">
                <span>Image URL</span>
                <input
                  className="google-input"
                  type="url"
                  value={campaignForm.creative.imageUrl}
                  onChange={(event) =>
                    updateNestedCampaignForm(
                      "creative",
                      "imageUrl",
                      event.target.value
                    )
                  }
                  required
                />
              </label>
              <label className="form-field">
                <span>Destination link</span>
                <input
                  className="google-input"
                  type="url"
                  value={campaignForm.creative.link}
                  onChange={(event) =>
                    updateNestedCampaignForm(
                      "creative",
                      "link",
                      event.target.value
                    )
                  }
                  required
                />
              </label>
              <label className="form-field">
                <span>Call to action</span>
                <select
                  className="google-input"
                  value={campaignForm.creative.callToActionType}
                  onChange={(event) =>
                    updateNestedCampaignForm(
                      "creative",
                      "callToActionType",
                      event.target.value
                    )
                  }
                >
                  {callToActionTypes.map((callToActionType) => (
                    <option key={callToActionType} value={callToActionType}>
                      {formatCampaignValue(callToActionType)}
                    </option>
                  ))}
                </select>
              </label>
            </div>

            <p className="google-muted-copy">
              Meta creates the campaign, ad set, creative, and ad in order.
              They all remain paused until you activate them in Meta.
            </p>
            {createCampaignError && (
              <div className="google-error" role="alert">
                {createCampaignError}
              </div>
            )}
            <div className="google-modal-actions">
              <button
                type="button"
                className="google-secondary-button"
                onClick={() => setShowCreateForm(false)}
                disabled={creatingCampaign}
              >
                Cancel
              </button>
              <button
                type="submit"
                className="google-primary-button"
                disabled={creatingCampaign}
              >
                {creatingCampaign ? "Creating..." : "Create campaign"}
              </button>
            </div>
          </form>
        </section>
      )}

      {editingCampaign && (
        <div className="google-modal-backdrop">
          <section
            className="google-edit-modal"
            role="dialog"
            aria-modal="true"
            aria-labelledby="edit-meta-campaign-title"
          >
            <div className="google-section-heading">
              <div>
                <span className="google-section-kicker">
                  CAMPAIGN {editingCampaign.id}
                </span>
                <h2 id="edit-meta-campaign-title">Edit campaign</h2>
              </div>
              <button
                className="google-modal-close"
                type="button"
                onClick={closeCampaignEditor}
                disabled={savingCampaign}
                aria-label="Close edit campaign"
              >
                ×
              </button>
            </div>
            <form className="google-edit-form" onSubmit={submitCampaignUpdate}>
              <label className="form-field">
                <span>Campaign name</span>
                <input
                  className="google-input"
                  value={editCampaignName}
                  onChange={(event) => setEditCampaignName(event.target.value)}
                  maxLength={255}
                  required
                />
              </label>
              <label className="form-field">
                <span>Status</span>
                <select
                  className="google-input"
                  value={editCampaignStatus}
                  onChange={(event) => setEditCampaignStatus(event.target.value)}
                >
                  <option value="ACTIVE">Active</option>
                  <option value="PAUSED">Paused</option>
                </select>
              </label>
              {editCampaignError && (
                <div className="google-error" role="alert">
                  {editCampaignError}
                </div>
              )}
              <div className="google-modal-actions">
                <button
                  type="button"
                  className="google-secondary-button"
                  onClick={closeCampaignEditor}
                  disabled={savingCampaign}
                >
                  Cancel
                </button>
                <button
                  type="submit"
                  className="google-primary-button"
                  disabled={savingCampaign}
                >
                  {savingCampaign ? "Saving..." : "Save changes"}
                </button>
              </div>
            </form>
          </section>
        </div>
      )}
    </div>
  );
}
