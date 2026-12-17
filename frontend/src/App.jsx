
import { BrowserRouter, Routes, Route, Link } from "react-router-dom";
import CreateCampaign from "./pages/CreateCampaign";
import Campaigns from "./pages/Campaigns";

export default function App() {
  return (
    <BrowserRouter>
      <div className="min-h-screen flex bg-gray-50">

        <aside className="w-60 bg-white border-r p-5">
          <h2 className="text-xl font-bold mb-8">
            Mandal Ads
          </h2>

          <nav className="flex flex-col gap-4">
            <Link to="/">Campaigns</Link>
            <Link to="/create">Create Campaign</Link>
          </nav>
        </aside>

        <main className="flex-1">
          <Routes>
            <Route path="/" element={<Campaigns />} />
            <Route path="/create" element={<CreateCampaign />} />
          </Routes>
        </main>

      </div>
    </BrowserRouter>
  );
}
