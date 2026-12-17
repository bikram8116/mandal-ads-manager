
export default function AdPreview({ ad }) {
  if (!ad) return null;

  const headlines = JSON.parse(ad.headlinesJson || "[]");
  const descriptions = JSON.parse(ad.descriptionsJson || "[]");

  return (
    <div className="bg-white border rounded-xl p-5 max-w-xl">
      <div className="text-sm text-gray-500 mb-2">
        Sponsored · {ad.finalUrl}
      </div>

      <h2 className="text-xl text-blue-700 font-medium">
        {headlines.map((item) => item.text).join(" | ")}
      </h2>

      <p className="text-gray-600 mt-2">
        {descriptions.map((item) => item.text).join(" ")}
      </p>

      <div className="text-sm text-green-700 mt-2">
        {ad.finalUrl}
      </div>
    </div>
  );
}
