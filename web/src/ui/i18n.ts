import i18n from 'i18next';
import { initReactI18next } from 'react-i18next';

const en = {
  overview:'Overview',topology:'Topology canvas',inventory:'Asset inventory',racks:'Rack elevation',lists:'Dynamic lists',settings:'Settings',
  search:'Search infrastructure',online:'Systems online',assets:'Assets',branches:'Branches',dynamicLists:'Dynamic lists',
  welcome:'Infrastructure, clearly connected',subtitle:'Monitor and manage the assets stored in your infrastructure database.',
  map:'Branch topology',layers:'Layers',details:'Selected asset',export:'Export to Excel',language:'فارسی',topologyHint:'Drag devices to arrange them. Connect the bottom handle of one device to the top handle of another to add a cable. Select a cable and press Delete to remove it.',
  infrastructureCloud:'INFRASTRUCTURE CLOUD',northstar:'Northstar Systems',workspace:'Workspace',apiConnected:'Database connection',
  signedInAs:'Signed in as',refreshData:'Refresh data',administrator:'Administrator',signOut:'Sign out',infrastructureOverview:'INFRASTRUCTURE OVERVIEW',
  addInfrastructure:'Add infrastructure',fromDatabase:'From database',sampleBranch:'Sample branch',availableLists:'Available lists',apiStatus:'API status',
  loading:'Loading…',connected:'Connected',liveData:'Live database data',liveFromBranch:'Live assets from selected branch',assetCount:'{{count}} assets loaded',
  refresh:'Refresh',noAssets:'No infrastructure assets found in this branch.',addFirstAsset:'Add the first asset',infrastructureAssets:'Infrastructure assets',
  assetsStoredInBranch:'{{count}} assets stored in this branch',addAsset:'Add asset',assetName:'Asset name',type:'Type',ipAddress:'IP address',manufacturer:'Manufacturer',model:'Model',
  rackElevation:'Rack elevation',rackFromDatabase:'Rack equipment is read from infrastructure records.',selectRack:'Select rack',rackA01:'Rack A01',unitPosition:'UNIT POSITION',deviceEquipment:'DEVICE / EQUIPMENT',
  listsFromDatabase:'{{count}} lists available',selectList:'Select a list',noRows:'This list has no rows yet.',noRacks:'No racks are defined in this branch.',assetNameEn:'Name (English)',assetNameFa:'Name (Persian)',saveAsset:'Save asset',
  signIn:'Sign in',firstAdmin:'Create initial administrator',authIntro:'Connect to your NetInfraCanvas database.',setupKey:'One-time setup key',username:'Username',password:'Password',createAdmin:'Create administrator',firstSetupLink:'First time here? Set up the first administrator',backToLogin:'Back to sign in',
  sessionExpired:'Your session expired. Please sign in again.',requestFailed:'The request failed.',setupFailed:'Initial setup failed.',setupComplete:'Administrator created. Sign in with the account you just made.',invalidLogin:'Username or password is incorrect.',loginServiceError:'The API could not process sign-in. Check its connection and server log.',assetAdded:'Asset saved to the database.',
  node_Room:'Room',node_Rack:'Rack',node_CoreSwitch:'Core switch',node_AccessSwitch:'Access switch',node_Router:'Router',node_Firewall:'Firewall',node_PhysicalServer:'Physical server',node_NVR:'NVR',node_Camera:'Camera',node_Other:'Other',
  appearance:'Appearance',appearanceDescription:'Choose how NetInfraCanvas looks on this device.',colorTheme:'Color theme',themeDescription:'The selected theme is saved in this browser.',darkMode:'Dark',lightMode:'Light',interfaceLanguage:'Interface language',languageDescription:'English uses left-to-right layout; Persian uses right-to-left layout.',connectionSettings:'Connection',connectionDescription:'Current application server information.',apiEndpoint:'API address',activeAccount:'Signed-in account',
  selectDevice:'Select device',selectRackFace:'Select rack face',startUnit:'Start U',unitSpan:'Unit span',frontFace:'Front face',rearFace:'Rear face',allocateDevice:'Allocate',removeAllocation:'Remove rack allocation',allocationSaved:'Rack allocation saved.',actions:'Actions',edit:'Edit',delete:'Delete',editAsset:'Edit asset',assetUpdated:'Asset updated.',assetDeleted:'Asset deleted.',confirmDeleteAsset:'Delete {{name}}? Connected cables and rack allocation for this asset will also be removed.',
};
const fa: Record<keyof typeof en,string> = {
  overview:'نمای کلی',topology:'بوم توپولوژی',inventory:'دارایی‌ها',racks:'نمای رک',lists:'فهرست‌های پویا',settings:'تنظیمات',
  search:'جست‌وجو در زیرساخت',online:'سامانه‌های متصل',assets:'دارایی‌ها',branches:'شعب',dynamicLists:'فهرست‌های پویا',
  welcome:'زیرساخت، یکپارچه و روشن',subtitle:'دارایی‌های ثبت‌شده در پایگاه‌دادهٔ زیرساخت را مشاهده و مدیریت کنید.',
  map:'توپولوژی شعبه',layers:'لایه‌ها',details:'دارایی انتخاب‌شده',export:'خروجی اکسل',language:'English',topologyHint:'برای چیدمان دستگاه‌ها آن‌ها را بکشید. برای افزودن کابل، دستگیرهٔ پایین یک دستگاه را به دستگیرهٔ بالای دستگاه دیگر وصل کنید. برای حذف کابل آن را انتخاب کنید و Delete بزنید.',
  infrastructureCloud:'ابر زیرساخت',northstar:'سامانه‌های نورث‌استار',workspace:'فضای کاری',apiConnected:'اتصال پایگاه‌داده',
  signedInAs:'واردشده با نام',refreshData:'به‌روزرسانی داده‌ها',administrator:'مدیر',signOut:'خروج',infrastructureOverview:'نمای کلی زیرساخت',
  addInfrastructure:'افزودن زیرساخت',fromDatabase:'از پایگاه‌داده',sampleBranch:'شعبهٔ نمونه',availableLists:'فهرست‌های موجود',apiStatus:'وضعیت API',
  loading:'در حال بارگذاری…',connected:'متصل',liveData:'دادهٔ زندهٔ پایگاه‌داده',liveFromBranch:'دارایی‌های زندهٔ شعبه',assetCount:'{{count}} دارایی بارگیری شد',
  refresh:'تازه‌سازی',noAssets:'در این شعبه دارایی زیرساختی پیدا نشد.',addFirstAsset:'افزودن اولین دارایی',infrastructureAssets:'دارایی‌های زیرساخت',
  assetsStoredInBranch:'{{count}} دارایی در این شعبه ثبت شده است',addAsset:'افزودن دارایی',assetName:'نام دارایی',type:'نوع',ipAddress:'نشانی IP',manufacturer:'سازنده',model:'مدل',
  rackElevation:'نمای رک',rackFromDatabase:'تجهیزات رک از اطلاعات زیرساخت خوانده می‌شوند.',selectRack:'انتخاب رک',rackA01:'رک A01',unitPosition:'شمارهٔ یونیت',deviceEquipment:'دستگاه / تجهیزات',
  listsFromDatabase:'{{count}} فهرست موجود',selectList:'انتخاب فهرست',noRows:'این فهرست هنوز ردیفی ندارد.',noRacks:'در این شعبه رکی تعریف نشده است.',assetNameEn:'نام (انگلیسی)',assetNameFa:'نام (فارسی)',saveAsset:'ذخیرهٔ دارایی',
  signIn:'ورود',firstAdmin:'ساخت مدیر اولیه',authIntro:'به پایگاه‌دادهٔ NetInfraCanvas متصل شوید.',setupKey:'کلید راه‌اندازی یک‌بارمصرف',username:'نام کاربری',password:'گذرواژه',createAdmin:'ساخت حساب مدیر',firstSetupLink:'بار اول است؟ مدیر اولیه را راه‌اندازی کنید',backToLogin:'بازگشت به ورود',
  sessionExpired:'نشست شما منقضی شده است. دوباره وارد شوید.',requestFailed:'درخواست انجام نشد.',setupFailed:'راه‌اندازی اولیه ناموفق بود.',setupComplete:'حساب مدیر ساخته شد. با حساب جدید وارد شوید.',invalidLogin:'نام کاربری یا گذرواژه نادرست است.',loginServiceError:'API نتوانست ورود را پردازش کند. اتصال و گزارش سرور را بررسی کنید.',assetAdded:'دارایی در پایگاه‌داده ذخیره شد.',
  node_Room:'اتاق',node_Rack:'رک',node_CoreSwitch:'سوئیچ مرکزی',node_AccessSwitch:'سوئیچ دسترسی',node_Router:'مسیریاب',node_Firewall:'فایروال',node_PhysicalServer:'سرور فیزیکی',node_NVR:'دستگاه ضبط تصویر',node_Camera:'دوربین',node_Other:'سایر',
  appearance:'ظاهر برنامه',appearanceDescription:'نمای NetInfraCanvas را در این دستگاه انتخاب کنید.',colorTheme:'تم رنگی',themeDescription:'انتخاب تم در همین مرورگر ذخیره می‌شود.',darkMode:'تیره',lightMode:'روشن',interfaceLanguage:'زبان رابط',languageDescription:'چیدمان انگلیسی چپ‌به‌راست و فارسی راست‌به‌چپ است.',connectionSettings:'اتصال',connectionDescription:'اطلاعات فعلی سرور برنامه.',apiEndpoint:'نشانی API',activeAccount:'حساب واردشده',
  selectDevice:'انتخاب دستگاه',selectRackFace:'انتخاب نمای رک',startUnit:'یونیت شروع',unitSpan:'تعداد یونیت',frontFace:'نمای جلو',rearFace:'نمای پشت',allocateDevice:'تخصیص به رک',removeAllocation:'حذف از رک',allocationSaved:'تخصیص رک ذخیره شد.',actions:'عملیات',edit:'ویرایش',delete:'حذف',editAsset:'ویرایش دارایی',assetUpdated:'دارایی ویرایش شد.',assetDeleted:'دارایی حذف شد.',confirmDeleteAsset:'دارایی {{name}} حذف شود؟ کابل‌های متصل و تخصیص رک آن هم حذف خواهند شد.',
};

i18n.use(initReactI18next).init({resources:{'en-US':{translation:en},'fa-IR':{translation:fa}},lng:localStorage.getItem('nic_language')??'en-US',fallbackLng:'en-US',interpolation:{escapeValue:false}});
export default i18n;
