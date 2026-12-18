# NewsSphere: Personalized News Recommendation System

> Smart News. Just for You.

NewsSphere is a full-stack news web app that ranks live headlines for each user with a custom **content-based recommendation engine written in C#**. Every article gets a personalized **match score (1-99%)** and a short explanation of why it was recommended.

## Screenshots

<img width="1920" height="1080" alt="Screenshot (209)" src="https://github.com/user-attachments/assets/3f4a7e79-d9ff-402d-807a-10bcf2c0f5ed" />
<img width="1920" height="1080" alt="Screenshot (208)" src="https://github.com/user-attachments/assets/99f6cffd-c392-4dbd-bc48-bf3f45973afa" />
<img width="1920" height="1080" alt="Screenshot (207)" src="https://github.com/user-attachments/assets/52c29e14-e885-49e0-a5c5-403113dba32d" />
<img width="1920" height="1080" alt="Screenshot (206)" src="https://github.com/user-attachments/assets/a665f178-c669-4857-a38d-9228a553f05c" />
<img width="1920" height="1080" alt="Screenshot (205)" src="https://github.com/user-attachments/assets/45ec511e-7b19-4dbb-8d88-235e5a7ca2cc" />
<img width="1920" height="1080" alt="Screenshot (204)" src="https://github.com/user-attachments/assets/f2c0ca41-98be-46de-8894-8b516d25c2e2" />



## Features

- Secure registration and login with **JWT Bearer authentication**
- Live headlines from **GNews / NewsAPI** across 7 categories (technology, business, sports, science, health, entertainment, general)
- Keyword extraction from each article, cached in SQL Server
- **Personalized "For You" feed** ranked by match score with a readable reason
- Interaction tracking (view, like, bookmark) that updates user interests automatically
- Search, bookmarks and reading history
- Responsive UI with light and dark mode, breaking-news ticker, hero carousel and trending list
- Built-in sample articles as a fallback when no API key is configured

## How the Recommendation Engine Works

Each candidate article gets a score from four components:

| Component | Points | Description |
|---|---|---|
| Category affinity | 0-45 | User's chosen categories plus decayed interaction signals |
| Keyword similarity | 0-40 | Overlap between article keywords and the user's keyword profile (like 3.0, bookmark 2.5, view 1.0) |
| Freshness | 0-15 | Newer articles score higher using exponential decay |
| Already-viewed penalty | -12 | Pushes unread stories to the top |

Older interactions lose weight over time, so recent reading habits matter most. The final score is normalized to 1-99.

## Tech Stack

- **Backend:** ASP.NET Core 8 Web API, C#
- **Database:** SQL Server (Express) with Entity Framework Core 8
- **Auth:** JWT Bearer, ASP.NET Core `PasswordHasher`
- **Frontend:** HTML5, CSS3, Vanilla JavaScript
- **API docs:** Swagger (Swashbuckle)
- **External API:** GNews / NewsAPI

## API Endpoints

**Auth** (`/api/auth`)
- `POST /register`: register and get a JWT
- `POST /login`: login and get a JWT
- `GET /me`: current user profile and interests
- `PUT /interests`: update selected categories

**News** (`/api/news`)
- `GET /feed?category=&query=`: live or cached articles
- `GET /recommended?refresh=&limit=`: personalized ranked articles
- `POST /interact`: record view, like or bookmark
- `GET /bookmarks`: saved articles
- `GET /history`: reading history

## Database

Tables: `Users`, `NewsArticles`, `UserInterests`, `UserInteractions`

## Getting Started

**Requirements:** .NET 8 SDK, SQL Server Express, Visual Studio 2022 (optional)

1. Clone the repository
   ```bash
   git clone https://github.com/neelendra888/NewsSphere.git
   cd NewsSphere/News_Recommendation_system
   ```
2. Open `appsettings.json` and set:
   - `ConnectionStrings:DefaultConnection`: your SQL Server connection string
   - `Jwt:Key`: your own secret key (**32+ characters**)
   - `NewsApi:ApiKey`: your free key from [gnews.io](https://gnews.io) (optional, sample articles are used if empty)
3. Create the database
   ```bash
   dotnet ef database update
   ```
4. Run the app
   ```bash
   dotnet run
   ```
5. Open the URL shown in the console. Swagger is available at `/swagger`.

## Future Improvements

- Collaborative filtering ("users with similar habits also read...")
- Semantic similarity using NLP / embeddings
- Hourly background sync with `BackgroundService`
- Daily email / push news digests

## Author

**Neelendra Singh**, .NET Full Stack Developer
[LinkedIn](https://www.linkedin.com/in/neelendra-singh-7159a8400/) | [GitHub](https://github.com/neelendra888)
