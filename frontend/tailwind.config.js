/** @type {import('tailwindcss').Config} */
export default {
  content: [
    "./index.html",
    "./src/**/*.{js,ts,jsx,tsx}",
  ],
  theme: {
    extend: {
      colors: {
        brand: {
          primary: "#2563EB",
          hover: "#1D4ED8",
          navy: "#1E3A8A",
        },
        ai: {
          primary: "#6366F1",
          bg: "#F5F3FF",
          border: "#8B5CF6",
        },
        canvas: "#F8FAFC",
        surface: "#FFFFFF",
        status: {
          new: {
            bg: "#EFF6FF",
            text: "#1D4ED8",
            border: "#BFDBFE",
          },
          triaged: {
            bg: "#F5F3FF",
            text: "#6D28D9",
            border: "#DDD6FE",
          },
          assigned: {
            bg: "#ECFDF5",
            text: "#047857",
            border: "#A7F3D0",
          },
          inProgress: {
            bg: "#FFFBEB",
            text: "#B45309",
            border: "#FDE68A",
          },
          resolved: {
            bg: "#F0FDF4",
            text: "#15803D",
            border: "#BBF7D0",
          },
          closed: {
            bg: "#F1F5F9",
            text: "#475569",
            border: "#CBD5E1",
          },
        },
      },
    },
  },
  plugins: [],
};
