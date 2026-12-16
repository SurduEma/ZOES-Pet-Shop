# ZOE'S Pet Shop

## About the Project

ZOE'S Pet Shop is an online store focused on premium pet products, specialized nutrition and care products for animals with specific needs.

Our goal is to make high-quality products more accessible to pet owners, especially those looking for alternatives to regular commercial pet food.

The store offers hypoallergenic food, specialized diets, nutritional supplements, dermatological care products and premium accessories. Some of these products are harder to find in regular pet shops and are often available in veterinary pharmacies.

The project is developed for the E-Commerce course, academic year 2026-2027.

## Team Members

### Surdu Corina Emanuela
**Frontend and Administration**

- Product catalog and product pages
- Search functionality
- Checkout interface and order history
- Administration panel
- Responsive design

### Mirea Marian Ilarie
**Backend and Payments**

- Database management
- User accounts and authentication
- Shopping cart functionality
- Payment integration
- Stock management
- Security and automated testing

## Technology Stack

- **Frontend:** HTML, CSS, Bootstrap 5
- **Backend:** C#, ASP.NET Core MVC
- **Database:** SQLite, Entity Framework Core
- **Authentication & Security:** ASP.NET Core Identity with BCrypt password hashing, role-based access (`Admin`, `Customer`), CSRF protection
- **Payments:** Stripe Checkout & signed Webhooks (Test Mode / Sandbox)
- **Testing:** xUnit (.NET) with SQLite in-memory
- **Version Control:** Git and GitHub

## Product Categories

The store includes 32 seeded products divided into 4 main categories.

### 1. Premium and Hypoallergenic Food
- Grain-free and limited-ingredient food
- Hypoallergenic food for sensitive pets
- Premium dry and wet food
- Food for specific dietary requirements

### 2. Specialized Nutrition and Supplements
- Veterinary-formulated diets
- Nutritional supplements
- Digestive support products
- Joint and mobility supplements

### 3. Hygiene and Specialized Care
- Dermatological shampoos
- Sensitive skin care products
- Grooming and hygiene products
- Specialized non-prescription care products

### 4. Toys and Premium Accessories
- Interactive toys
- Premium beds and blankets
- Collars and leashes
- Feeding accessories

## Target Customers

Our target customers are pet owners who want to provide better nutrition and care for their animals.

We especially focus on people who have pets with food sensitivities, allergies or specific nutritional needs and who may have difficulty finding suitable products in regular pet stores.

## Main Features

Customers can:

- Browse paginated products (12 per page) organized by category
- Search for products by name
- View detailed product information
- Check prices and stock availability
- Create an account, log in, and manage saved shipping addresses
- Add, update and remove products from the cart (guest session cart merges automatically on login)
- Complete the 3-step checkout process (shipping address, delivery method, order review)
- Make simulated payments using Stripe Checkout (Sandbox)
- View their order history (`My Orders`), filter by status, retry unpaid orders, or cancel orders

Administrators can manage products (including image uploads), categories, stock levels, and all customer orders (`New`, `Paid`, `Unpaid`, `Shipped`, `Delivered`, `Cancelled`).

## Project Requirements

All mandatory requirements have been implemented:

- [x] **A1:** Product catalog and product pages (paginated at 12 products/page, category filtering, product details)
- [x] **A2:** Basic product search (text search by name with empty-state message)
- [x] **A3:** Shopping cart (guest + persistent user cart with merge on login, stock validation, server-side totals)
- [x] **A4:** User accounts (BCrypt password hashing, `Admin` & `Customer` roles, saved delivery addresses)
- [x] **A5:** Checkout process (3-step flow: address, delivery method, review + order confirmation number)
- [x] **A6:** Sandbox payment (Stripe Checkout + verified `/webhooks/stripe` handler; declined payments remain `Unpaid`)
- [x] **A7:** Stock management (atomic stock deduction, overselling prevention, stock restoration on cancellation)
- [x] **A8:** Order history (`My Orders` and order details)
- [x] **A9:** Administration panel (custom-built dashboard, product & category CRUD, image upload, order status management)
- [x] **A10:** Basic security (BCrypt, server-side role authorization, CSRF tokens, EF Core parameterized queries, `.env` secrets)
- [x] **A11:** Responsive design (Bootstrap 5, usable down to 360px viewport width)
- [x] **A12:** Automated tests (19 xUnit tests covering cart, totals, orders, webhooks, stock, and BCrypt)

### Implemented Bonus Features

None.

### AI Tools Used

- **Google Gemini:** Used for assistance with planning, documentation, implementation guidance, test scaffolding, and troubleshooting. All code was reviewed, integrated, and tested by the team.

## Setup & Run

### 1. Prerequisites
- [.NET SDK](https://dotnet.microsoft.com/) (matching the project target framework)
- [Stripe CLI](https://docs.stripe.com/stripe-cli) (for forwarding local webhooks)

### 2. Environment Variables
Create a `.env` file inside `ZoesPetShop/` based on `ZoesPetShop/.env.example`:

```env
Stripe__SecretKey=sk_test_YOUR_STRIPE_SECRET_KEY
Stripe__WebhookSecret=whsec_YOUR_STRIPE_WEBHOOK_SECRET
```

### 3. Run the Application
Database migrations and seed data run automatically on startup.

From Visual Studio press **F5**, or via CLI:

```powershell
cd ZoesPetShop
dotnet run
```

### 4. Forward Stripe Webhooks Locally
In a separate terminal (replace `59475` with your local HTTPS port):

```powershell
stripe login
stripe listen --events checkout.session.completed,checkout.session.async_payment_succeeded,checkout.session.async_payment_failed,checkout.session.expired,payment_intent.payment_failed --forward-to https://localhost:59475/webhooks/stripe --skip-verify
```

Copy the generated `whsec_...` signing secret into `ZoesPetShop/.env` and restart the application.

## Seeded Test Accounts

| Role | Email | Password |
| :--- | :--- | :--- |
| **Admin** | `admin@zoespetshop.ro` | `Admin123!` |
| **Customer** | `client@zoespetshop.ro` | `Client123!` |

Stripe test cards (any future expiry date and 3-digit CVC):
- **Approved payment:** `4242 4242 4242 4242`
- **Declined payment:** `4000 0000 0000 0002`

## Running Automated Tests

```powershell
dotnet test
```

## Market Research

We analyzed three existing pet stores to understand common e-commerce features and identify possible improvements.

### Zooplus
Website: https://www.zooplus.ro

- Detailed product categories
- Product descriptions and customer reviews
- Discounts and special offers

### Fressnapf
Website: https://www.fressnapf.de

- Easy navigation
- Product categories based on animal type
- Wide selection of pet supplies

### Maxi Pet
Website: https://maxi-pet.ro

- Product availability information
- Search and filtering options
- Promotions and product descriptions

### What Makes Our Store Different

While these stores offer a wide range of standard pet products, ZOE'S Pet Shop focuses more on premium and specialized products.

We want customers to find hypoallergenic food, specialized nutrition and care products in one place, without having to search multiple pet stores or veterinary pharmacies.

## Development Plan

| Week | Planned Work |
|------|--------------|
| 4 | Repository setup, database design and sample products |
| 5 | User accounts and product catalog |
| 6 | Product search and responsive design |
| 7 | P2 presentation and working prototype |
| 8 | Shopping cart and checkout |
| 9 | Stripe test payments and stock management |
| 10 | Order history, administration panel and security |
| 11 | Automated testing and bug fixes |
| 12 | Final preparation and P3 presentation |

## Project Status

**Current stage: P3 - Final Release**

All mandatory requirements (`A1–A12`) have been implemented, verified end-to-end with Stripe Sandbox webhooks, and covered by 19 automated xUnit tests.

## Project Goal

Our goal is to provide a functional online pet shop that offers a convenient shopping experience, with a focus on premium nutrition and specialized pet care products that are not always easy to find in traditional pet stores.
