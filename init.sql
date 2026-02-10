CREATE TABLE IF NOT EXISTS public.products (
    id SERIAL PRIMARY KEY,
    name VARCHAR(100) NOT NULL,
    price DECIMAL(10,2) NOT NULL,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
);

INSERT INTO public.products (name, price) VALUES
    ('Widget A', 19.99),
    ('Widget B', 29.99),
    ('Gadget C', 49.99);
