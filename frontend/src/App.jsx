import { BrowserRouter, Navigate, NavLink, Route, Routes } from "react-router-dom";
import { previewPlatforms } from "./data/previewPlatforms";
import Campaigns from "./pages/Campaigns";
import CreateCampaign from "./pages/CreateCampaign";
import GoogleAdsDashboard from "./pages/GoogleAdsDashboard";
import LinkedInAds from "./pages/LinkedInAds";
import MetaAds from "./pages/MetaAds";
import PlatformPreview from "./pages/PlatformPreview";
import Platforms from "./pages/Platforms";

function BrandMark() {
  return (
    <span className="brand-mark" aria-hidden="true">
      <span className="brand-blue" />
      <span className="brand-red" />
      <span className="brand-yellow" />
      <span className="brand-green" />
    </span>
  );
}

function App() {
  return (
    <BrowserRouter>
      <div className="app-shell">
        <aside className="sidebar">
          <NavLink to="/" className="brand">
            <BrandMark />
            <span>Mandal Ads</span>
          </NavLink>

          <div className="workspace-label">WORKSPACE</div>
          <nav className="side-nav" aria-label="Main navigation">
            <NavLink to="/" end className={({ isActive }) => `nav-link${isActive ? " active" : ""}`}>
              <span className="nav-icon" aria-hidden="true">⌂</span>
              <span>Ad platforms</span>
            </NavLink>
            <NavLink to="/google-ads" className={({ isActive }) => `nav-link${isActive ? " active" : ""}`}>
              <span className="nav-icon google-nav-icon" aria-hidden="true">G</span>
              <span>Google Ads</span>
            </NavLink>
            <NavLink to="/campaigns" className={({ isActive }) => `nav-link${isActive ? " active" : ""}`}>
              <span className="nav-icon" aria-hidden="true">▤</span>
              <span>Saved campaigns</span>
            </NavLink>
            {previewPlatforms.map((platform) => (
              <NavLink
                key={platform.id}
                to={platform.route}
                className={({ isActive }) => `nav-link${isActive ? " active" : ""}`}
              >
                <span className={`nav-icon provider-nav-icon provider-nav-${platform.theme}`} aria-hidden="true">
                  {platform.mark}
                </span>
                <span>{platform.name}</span>
                {!["meta", "linkedin"].includes(platform.id) && (
                  <span className="nav-soon">Preview</span>
                )}
              </NavLink>
            ))}
          </nav>

          <div className="sidebar-bottom">
            <div className="account-avatar">M</div>
            <div>
              <strong>My workspace</strong>
              <span>Demo account</span>
            </div>
            <span className="account-menu" aria-hidden="true">···</span>
          </div>
        </aside>

        <main className="main-area">
          <header className="topbar">
            <div className="breadcrumb"><span>Workspace</span><span className="breadcrumb-divider">/</span><strong>Advertising</strong></div>
            <div className="topbar-status"><span className="status-dot" /> All changes saved</div>
          </header>
          <div className="page-area">
            <Routes>
              <Route path="/" element={<Platforms />} />
              <Route path="/google-ads" element={<GoogleAdsDashboard />} />
              <Route path="/campaigns" element={<Campaigns />} />
              <Route path="/campaigns/create" element={<CreateCampaign />} />
              <Route path="/meta-ads" element={<MetaAds />} />
              <Route path="/linkedin-ads" element={<LinkedInAds />} />
              {previewPlatforms
                .filter((platform) => !["meta", "linkedin"].includes(platform.id))
                .map((platform) => (
                <Route
                  key={platform.id}
                  path={platform.route}
                  element={<PlatformPreview platform={platform} />}
                />
                ))}
              <Route path="/google-ads/create" element={<Navigate to="/campaigns/create" replace />} />
              <Route path="/create" element={<Navigate to="/campaigns/create" replace />} />
              <Route path="*" element={<Navigate to="/" replace />} />
            </Routes>
          </div>
        </main>
      </div>
    </BrowserRouter>
  );
}

export default App;
