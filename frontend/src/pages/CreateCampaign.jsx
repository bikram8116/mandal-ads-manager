
import { useState } from "react";
import { createCampaign } from "../services/adService";

const toDateInputValue = (date) =>
  `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, "0")}-${String(date.getDate()).padStart(2, "0")}`;
const defaultStartDate = new Date();
const defaultEndDate = new Date(defaultStartDate);
defaultEndDate.setDate(defaultEndDate.getDate() + 30);

const initialForm = {
  name: "",
  status: "PAUSED",
  advertisingChannelType: "SEARCH",
  biddingStrategyType: "MAXIMIZE_CLICKS",
  budgetMicros: 500000000,
  startDate: toDateInputValue(defaultStartDate),
  endDate: toDateInputValue(defaultEndDate),
  adGroupName: "",
  adFinalUrl: "",
  headlines: ["", "", ""],
  descriptions: ["", ""],
  path1: "",
  path2: "",
};

export default function CreateCampaign() {
  const [form, setForm] = useState(initialForm);
  const [loading, setLoading] = useState(false);
  const [message, setMessage] = useState("");

  const update = (key, value) => {
    setForm((prev) => ({ ...prev, [key]: value }));
  };

  const updateArray = (key, index, value) => {
    setForm((prev) => {
      const updated = [...prev[key]];
      updated[index] = value;
      return { ...prev, [key]: updated };
    });
  };

  const addField = (key, max) => {
    if (form[key].length < max) {
      update(key, [...form[key], ""]);
    }
  };

  const removeField = (key, index, min) => {
    if (form[key].length > min) {
      update(
        key,
        form[key].filter((_, i) => i !== index)
      );
    }
  };

  const handleSubmit = async (e) => {
    e.preventDefault();
    setLoading(true);
    setMessage("");

    try {
      const payload = {
        ...form,
        budgetMicros: Math.round(Number(form.budgetMicros)),
        headlines: form.headlines.filter((x) => x.trim()),
        descriptions: form.descriptions.filter((x) => x.trim()),
      };

      const result = await createCampaign(payload);

      setMessage(result.message);
      setForm(initialForm);
    } catch (error) {
      setMessage(
        error.response?.data?.detail ||
        error.response?.data?.title ||
        (typeof error.response?.data === "string" ? error.response.data : null) ||
        "Unable to create campaign."
      );
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="campaign-form-page">
      <div className="campaign-header">
        <div>
          <span className="campaign-eyebrow">WORKSPACE</span>
          <h1>Save campaign draft</h1>
          <p className="campaign-subtitle">
            This saves a campaign in the workspace; it does not publish it to Google Ads.
          </p>
        </div>
      </div>

      <form onSubmit={handleSubmit} className="campaign-form">
        <section className="campaign-form-card">
          <h2>Campaign details</h2>
          <div className="form-grid">

          <input
            className="google-input"
            placeholder="Campaign Name"
            value={form.name}
            onChange={(e) => update("name", e.target.value)}
            required
          />

          <input
            className="google-input"
            placeholder="Ad Group Name"
            value={form.adGroupName}
            onChange={(e) => update("adGroupName", e.target.value)}
            required
          />

          <select
            className="google-input"
            value={form.advertisingChannelType}
            onChange={(e) =>
              update("advertisingChannelType", e.target.value)
            }
          >
            <option value="SEARCH">Search</option>
          </select>

          <select
            className="google-input"
            value={form.biddingStrategyType}
            onChange={(e) =>
              update("biddingStrategyType", e.target.value)
            }
          >
            <option value="MAXIMIZE_CLICKS">Maximize Clicks</option>
            <option value="MAXIMIZE_CONVERSIONS">
              Maximize Conversions
            </option>
          </select>

          <div className="form-field">
            <label>Daily budget (₹)</label>
            <input
              type="number"
              min="1"
              className="google-input"
              value={form.budgetMicros / 1000000}
              onChange={(e) => update("budgetMicros", Number(e.target.value) * 1000000)}
              required
            />
          </div>

          <div className="form-field">
            <label>Start date</label>
            <input
              type="date"
              className="google-input"
              value={form.startDate}
              onChange={(e) => update("startDate", e.target.value)}
              required
            />
          </div>

          <div className="form-field">
            <label>End date</label>
            <input
              type="date"
              className="google-input"
              value={form.endDate}
              onChange={(e) => update("endDate", e.target.value)}
            />
          </div>
          </div>
        </section>

        <section className="campaign-form-card">
          <h2>Advertisement details</h2>
          <div className="form-stack">

          <input
            className="google-input"
            placeholder="Final URL"
            type="url"
            value={form.adFinalUrl}
            onChange={(e) => update("adFinalUrl", e.target.value)}
            required
          />

          <h3 className="form-section-title">Headlines <span>3–15</span></h3>

          {form.headlines.map((headline, index) => (
            <div key={index} className="flex gap-2">
              <input
                className="google-input dynamic-input"
                maxLength={30}
                placeholder={`Headline ${index + 1}`}
                value={headline}
                onChange={(e) =>
                  updateArray("headlines", index, e.target.value)
                }
              />

              {form.headlines.length > 3 && (
                <button
                  type="button"
                  onClick={() =>
                    removeField("headlines", index, 3)
                  }
                  className="dynamic-remove"
                >
                  Remove
                </button>
              )}
            </div>
          ))}

          <button
            type="button"
            onClick={() => addField("headlines", 15)}
            className="dynamic-add"
          >
            + Add headline
          </button>

          <h3 className="form-section-title">Descriptions <span>2–4</span></h3>

          {form.descriptions.map((description, index) => (
            <div key={index} className="flex gap-2">
              <textarea
                className="google-input dynamic-input"
                maxLength={90}
                placeholder={`Description ${index + 1}`}
                value={description}
                onChange={(e) =>
                  updateArray("descriptions", index, e.target.value)
                }
              />

              {form.descriptions.length > 2 && (
                <button
                  type="button"
                  onClick={() =>
                    removeField("descriptions", index, 2)
                  }
                  className="dynamic-remove"
                >
                  Remove
                </button>
              )}
            </div>
          ))}

          <button
            type="button"
            onClick={() => addField("descriptions", 4)}
            className="dynamic-add"
          >
            + Add description
          </button>

          <input
            className="google-input"
            placeholder="Path 1"
            value={form.path1}
            onChange={(e) => update("path1", e.target.value)}
          />

          <input
            className="google-input"
            placeholder="Path 2"
            value={form.path2}
            onChange={(e) => update("path2", e.target.value)}
          />
          </div>
        </section>

        <button
          type="submit"
          disabled={loading}
          className="google-primary-button google-submit-button"
        >
          {loading ? "Saving..." : "Save campaign"}
        </button>

        {message && (
          <p className="text-sm font-medium">{message}</p>
        )}
      </form>
    </div>
  );
}
