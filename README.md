# NetInfraCanvas

**An open-source workspace for IT infrastructure inventory and network topology.** NetInfraCanvas combines a .NET 10 Web API, SQL Server, and a React + TypeScript web client.

**سامانه‌ای متن‌باز برای مدیریت دارایی‌های زیرساخت فناوری اطلاعات و نمایش توپولوژی شبکه.** NetInfraCanvas از یک API مبتنی بر .NET 10، پایگاه‌دادهٔ SQL Server و رابط وب React و TypeScript تشکیل شده است.

## Documentation / مستندات

- [English README](README.en.md)
- [راهنمای فارسی](README.fa.md)

## Project status / وضعیت پروژه

This repository currently provides a usable local MVP: SQL schema, admin sign-in, Dapper API, editable assets, draggable topology with persistent cables, rack allocations, dynamic-list reads, Excel exports, and bilingual light/dark React UI.

این مخزن یک MVP محلی قابل استفاده فراهم می‌کند: ساختار SQL، ورود مدیر، API مبتنی بر Dapper، مدیریت دارایی، توپولوژی قابل جابه‌جایی با کابل‌های ذخیره‌شونده، تخصیص رک، خواندن فهرست پویا، خروجی اکسل و رابط فارسی/انگلیسی با تم روشن/تیره.

**It does not yet implement every feature in the original specification and is not production-ready.** Refresh-token lifecycle, password disclosure, dynamic-list editing, switch-port/VLAN management, live device polling, and audit workflows are outstanding. The client stores its short-lived access token in browser local storage. Do not expose it as a production service until these areas and deployment security have been completed and reviewed.

**این پروژه هنوز همهٔ قابلیت‌های مشخصات اولیه را ندارد و آمادهٔ بهره‌برداری عملیاتی نیست.** تمدید توکن، نمایش امن رمزها، ویرایش فهرست پویا، مدیریت پورت/VLAN، پایش زندهٔ دستگاه‌ها و گزارش رویدادها باقی مانده‌اند. رابط فعلی توکن کوتاه‌عمر را در localStorage مرورگر نگه می‌دارد. تا تکمیل و بازبینی این بخش‌ها و امنیت استقرار، سرویس را در دسترس محیط عملیاتی قرار ندهید.

## Quick links / پیوندهای سریع

- API: [`src/NetInfraCanvas.Api`](src/NetInfraCanvas.Api)
- Web client: [`web`](web)
- SQL initialization: [`database/001-initial.sql`](database/001-initial.sql)
- Example configuration: [`appsettings.example.json`](src/NetInfraCanvas.Api/appsettings.example.json)
- License: [`LICENSE`](LICENSE)
- Local Windows setup scripts: [`scripts`](scripts)
- Contributing: [`CONTRIBUTING.md`](CONTRIBUTING.md)
- Security policy: [`SECURITY.md`](SECURITY.md)

## License / مجوز

MIT. See [LICENSE](LICENSE). / مجوز MIT؛ متن کامل در فایل [LICENSE](LICENSE) آمده است.
