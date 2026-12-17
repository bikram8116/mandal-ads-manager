
import { useState } from "react";
import { createCampaign } from "../services/adService";

const initialForm = {
  name: "",
  status: "PAUSED",
  advertisingChannelType: "SEARCH",
  biddingStrategyType: "MAXIMIZE_CLICKS",
  budgetMicros: 500000000,
  startDate: "2026-12-16",
  endDate: "2027-01-16",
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
        error.response?.data?.title ||
        error.response?.data ||
        "Unable to create campaign."
      );
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="max-w-4xl mx-auto p-6">
      <h1 className="text-2xl font-bold mb-2">
        Create Campaign
      </h1>

      <p className="text-gray-500 mb-6">
        Configure your advertising campaign.
      </p>

      <form onSubmit={handleSubmit} className="space-y-6">

        <section className="bg-white p-5 rounded-xl shadow-sm space-y-4">
          <h2 className="font-semibold text-lg">
            Campaign Details
          </h2>

          <input
            className="border rounded-lg p-3 w-full"
            placeholder="Campaign Name"
            value={form.name}
            onChange={(e) => update("name", e.target.value)}
            required
          />

          <input
            className="border rounded-lg p-3 w-full"
            placeholder="Ad Group Name"
            value={form.adGroupName}
            onChange={(e) => update("adGroupName", e.target.value)}
            required
          />

          <select
            className="border rounded-lg p-3 w-full"
            value={form.advertisingChannelType}
            onChange={(e) =>
              update("advertisingChannelType", e.target.value)
            }
          >
            <option value="SEARCH">Search</option>
          </select>

          <select
            className="border rounded-lg p-3 w-full"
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

          <label className="block text-sm font-medium">
            Daily Budget (₹)
          </label>

          <input
            type="number"
            min="1"
            className="border rounded-lg p-3 w-full"
            value={form.budgetMicros / 1000000}
            onChange={(e) =>
              update(
                "budgetMicros",
                Number(e.target.value) * 1000000
              )
            }
            required
          />

          <label className="block text-sm font-medium">
            Start Date
          </label>

          <input
            type="date"
            className="border rounded-lg p-3 w-full"
            value={form.startDate}
            onChange={(e) => update("startDate", e.target.value)}
            required
          />

          <label className="block text-sm font-medium">
            End Date
          </label>

          <input
            type="date"
            className="border rounded-lg p-3 w-full"
            value={form.endDate}
            onChange={(e) => update("endDate", e.target.value)}
          />
        </section>

        <section className="bg-white p-5 rounded-xl shadow-sm space-y-4">
          <h2 className="font-semibold text-lg">
            Advertisement Details
          </h2>

          <input
            className="border rounded-lg p-3 w-full"
            placeholder="Final URL"
            type="url"
            value={form.adFinalUrl}
            onChange={(e) => update("adFinalUrl", e.target.value)}
            required
          />

          <h3 className="font-medium">Headlines (3-15)</h3>

          {form.headlines.map((headline, index) => (
            <div key={index} className="flex gap-2">
              <input
                className="border rounded-lg p-3 flex-1"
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
                  className="text-red-500"
                >
                  Remove
                </button>
              )}
            </div>
          ))}

          <button
            type="button"
            onClick={() => addField("headlines", 15)}
            className="text-blue-600"
          >
            + Add headline
          </button>

          <h3 className="font-medium">Descriptions (2-4)</h3>

          {form.descriptions.map((description, index) => (
            <div key={index} className="flex gap-2">
              <textarea
                className="border rounded-lg p-3 flex-1"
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
                  className="text-red-500"
                >
                  Remove
                </button>
              )}
            </div>
          ))}

          <button
            type="button"
            onClick={() => addField("descriptions", 4)}
            className="text-blue-600"
          >
            + Add description
          </button>

          <input
            className="border rounded-lg p-3 w-full"
            placeholder="Path 1"
            value={form.path1}
            onChange={(e) => update("path1", e.target.value)}
          />

          <input
            className="border rounded-lg p-3 w-full"
            placeholder="Path 2"
            value={form.path2}
            onChange={(e) => update("path2", e.target.value)}
          />
        </section>

        <button
          type="submit"
          disabled={loading}
          className="bg-blue-600 text-white px-6 py-3 rounded-lg disabled:opacity-50"
        >
          {loading ? "Creating..." : "Create Campaign"}
        </button>

        {message && (
          <p className="text-sm font-medium">{message}</p>
        )}
      </form>
    </div>
  );
}
