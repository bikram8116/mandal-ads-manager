import { Link } from "react-router-dom";
import { previewPlatforms } from "../data/previewPlatforms";

function GoogleSymbol() {
  return <span className="google-symbol" aria-label="Google">G</span>;
}

export default function Platforms() {
  const platformCards = [
    {
      id: "google",
      title: "Google Ads",
      route: "/google-ads",
      theme: "google",
      mark: <GoogleSymbol />,
      kicker: "SEARCH · DISPLAY · VIDEO",
      description: "Reach customers across Google Search, YouTube, and millions of partner sites.",
      features: ["Browse live campaigns", "Edit names, status, and budgets"],
      status: "Workspace ready",
      action: "Open Google Ads",
    },
    ...previewPlatforms.map((platform) => ({
      ...platform,
      title: platform.name,
      route: platform.route,
      mark: platform.mark,
      features: platform.id === "meta"
        ? ["Connect a Meta Ads account", "View accessible ad accounts"]
        : platform.id === "linkedin"
          ? ["Connect a LinkedIn Ads account", "Create and manage campaigns"]
        : platform.features,
      status: ["meta", "linkedin"].includes(platform.id)
        ? "Workspace ready"
        : "UI preview",
      action: ["meta", "linkedin"].includes(platform.id)
        ? `Open ${platform.name}`
        : `Explore ${platform.name}`,
    })),
  ];

  return (
    <div className="platform-page">
      <div className="eyebrow"><span className="eyebrow-line" /> YOUR ADVERTISING HUB</div>
      <div className="platform-heading">
        <div>
          <h1>Where do you want to advertise?</h1>
          <p>Choose a platform to manage campaigns and bring your next idea to life.</p>
        </div>
        <div className="platform-count"><span>05</span> platforms available</div>
      </div>

      <div className="platform-grid">
        {platformCards.map((platform) => (
          <article className={`platform-card platform-card-${platform.theme}`} key={platform.id}>
            <div className="platform-card-top">
              <div className={`platform-logo platform-logo-${platform.theme}`}>
                {platform.mark}
              </div>
              {["google", "meta", "linkedin"].includes(platform.id) ? (
                <span className="platform-status"><span className="status-dot" /> {platform.status}</span>
              ) : (
                <span className="preview-status"><span /> {platform.status}</span>
              )}
            </div>
            <div className="platform-card-copy">
              <div className="platform-kicker">{platform.kicker}</div>
              <h2>{platform.title}</h2>
              <p>{platform.description}</p>
            </div>
            <div className="platform-features">
              {platform.features.map((feature) => (
                <span key={feature}><i>✓</i> {feature}</span>
              ))}
            </div>
            <Link className={`platform-action platform-action-${platform.theme}`} to={platform.route}>
              {platform.action} <span aria-hidden="true">↗</span>
            </Link>
            <div className="card-decoration" aria-hidden="true"><span /><span /><span /></div>
          </article>
        ))}
      </div>

      <div className="platform-footnote">
        <span className="footnote-icon" aria-hidden="true">✦</span>
        <span><strong>One workspace, more reach.</strong> Connect Google Ads, Meta Ads, or LinkedIn Ads to access live accounts; other platform screens are previews.</span>
      </div>
    </div>
  );
}
