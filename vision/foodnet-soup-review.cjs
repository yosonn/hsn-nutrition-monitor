const {noodleWord} = require('./foodnet-staples.cjs');
const soup = /湯|羹|燉鍋|薑母鴨|鍋物/;
const parcel = /水餃|餃子|肉餃|湯餃|餛飩|雲吞/;
const poultry = /帶骨禽肉|禽肉|雞肉|雞腿|土雞|雞翅|鴨肉|鴨腿|鴨胸|鴨塊|鴨翅/;
const garlic = /大蒜|蒜頭|蒜瓣/;
const choice = (...values) => ({ type: 'string', enum: values });
const properties = {
  visibleShape: { type: 'string' },
  parcel: choice('none', 'unclear', 'jiaozi', 'wonton'),
  broth: choice('none', 'unclear', 'separate_bowl', 'same_bowl'),
  visibleEgg: choice('none','unclear','ribbons','white_and_yolk'),
  totalGrams: { type: ['integer','null'] },
};
const layout = {
  schema: { type: 'object', properties, required: Object.keys(properties), additionalProperties: false },
  maxTokens: 260, bestEffort: true,
  prompt: 'Scan foreground, edges and background including other dishes. First describe in English the wrapper shape and soup location you actually see, or describe the actual food if there are no parcels. A boiled jiaozi is a plump filled parcel with a closed pinched seam along its thick wrapper. A wonton has loose floppy thin square corners. Ribbons of egg, sliced tofu, ordinary meat and folded leaves are not parcels. Only include an actual serving of soup, either around the parcels or in another bowl; dipping sauce is not soup. Check for separately visible cooked egg ribbons or egg white with yolk. Estimate edible grams for ALL visible food and broth together only when assessable. Respond in JSON.',
};
const shapeReview = {
  raw: true, bestEffort: true, maxTokens: 150,
  prompt: 'Scan foreground, edges and background including other dishes. Are there any boiled dumplings? A jiaozi is a plump filled parcel with a closed pinched seam along its thick wrapper; a wonton has loose floppy thin square corners. Ribbons of egg, sliced tofu, ordinary meat and folded leaves are not parcels. Is there also an actual serving of soup, either surrounding the parcels or in another bowl? A dipping saucer is not soup. Answer in English, 4 lines: wrapper shape and location; parcel: jiaozi / wonton / neither / unclear; soup: separate bowl / same bowl / none / unclear; estimated edible grams for ALL the visible food and broth combined, only when assessable.',
};
const cut = {
  raw: true, bestEffort: true, maxTokens: 110,
  prompt: 'Inspect only the pieces of poultry in the soup. Start with the actual flesh, skin or limb shape in the image. Compare chunky pale fibrous cuts with thin supple skin to dense dark red cut surfaces with a distinct fat layer or a long narrow duck limb. A brown broth, garlic or ginger does not identify species. If there is no recognizable poultry cut, say unclear. Reply in exactly two lines: visible cut: <brief description in English>; best visual match: <chicken, duck, or unclear>.',
};
const portionReview = {
  bestEffort: true, maxTokens: 105,
  schema: { type: 'object', properties: { portions: { type:'string' }, grams: { type: ['integer','null'] } },
    required:['portions','grams'], additionalProperties:false },
  prompt: 'Estimate the combined edible serving in grams from the visible portions of food AND soup. First describe the number of pieces, approximate bowl fill and portions in view; exclude dishes and cutlery. Give the estimated total grams as a number, or null if the servings are too obscured to estimate.',
};

async function reviewSoup(prediction, reviewPhoto, grid, closeup, inspectCrop) {
  let { category, ingredients, estimatedWeightG } = prediction;
  if (!soup.test(category) && !parcel.test(category)) return prediction;
  if ((noodleWord.test(category) || /便當|米飯/.test(category)) && !parcel.test(category)) return prediction;
  const birdSoup = soup.test(category) && (poultry.test([category,...ingredients].join(' ')) ||
    (/肉/.test(category) && ingredients.some(label => garlic.test(label))));
  // A vague protein in a mixed soup must not suppress the separate-plate
  // check. Keep named proteins, and keep unconfirmed labels in ordinary soups.
  const weakCut = birdSoup && /酸辣|豆腐|蛋花|蔬菜|海鮮|玉米|羹/.test(category)
    && !poultry.test(category) && !ingredients.some(s => /雞|鴨/.test(s));
  let unverifiedCut = false;
  if (birdSoup) {
    const reply = await reviewPhoto(cut);
    const parts = reply?.toLowerCase().split(/best visual match\s*:/);
    if (parts?.length === 2) {
      const detail = parts[0];
      const darkCut = /dark (?:red|dense)|dense dark/.test(detail) && /fat layer|fat band/.test(detail);
      const paleCut = /pale|white|light.colou?red/.test(detail) && /fibrous|chunk|thin skin|joint/.test(detail);
      const duck = (darkCut && (/duck/.test(parts[1]) || /鴨/.test(category))) ||
        (/duck/.test(parts[1]) && /long|narrow|slender/.test(detail) && /leg|limb/.test(detail));
      const chicken = !darkCut && paleCut && /chicken/.test(parts[1]);
      if (duck || chicken) {
        if (ingredients.some(label => label.includes('雞') && poultry.test(label)) &&
            ingredients.some(label => label.includes('鴨') && poultry.test(label))) return prediction;
        const species = duck ? '鴨' : '雞';
        if (!category.includes(species)) category = ingredients.some(label => garlic.test(label)) ? '蒜頭'+species+'湯' : species+'肉湯';
        const meat = species+'肉';
        // A poultry close-up cannot exclude separately identified beef or pork in a mixed pot.
        const hasPoultryLabel = ingredients.some(label => poultry.test(label));
        const otherMeats = ingredients.filter(label => /^(?:牛肉|豬肉)$/.test(label));
        ingredients = [...new Set(ingredients.map(label => poultry.test(label) ||
          (!hasPoultryLabel && otherMeats.length === 1 && label === otherMeats[0]) ? meat : label))];
        if (!ingredients.includes(meat)) ingredients.unshift(meat);
      } else if (ingredients.includes('帶骨禽肉') && /雞|鴨/.test(category) && !ingredients.some(label => /鴨肉|雞肉|雞腿|鴨腿/.test(label))) {
        category = ingredients.some(label => garlic.test(label)) ? '蒜頭帶骨禽肉湯' : '帶骨禽肉湯';
      }
    }
    unverifiedCut = weakCut && !poultry.test(category) && /visible cut:\s*unclear.*best visual match:\s*unclear/is.test(reply ?? '');
    if (!unverifiedCut) return { ...prediction, category, ingredients, estimatedWeightG };
  }
  const evidence = await reviewPhoto(layout) ?? {};
  const shape = /pinch|pleat|crimp|sealed|crescent|folded (?:edge|seam)|plump.{0,15}(?:dough|wrapper)/;
  const detail = String(evidence.visibleShape ?? '').toLowerCase();
  const likely = evidence.parcel === 'jiaozi' || parcel.test(category) || /酸辣|豆腐湯/.test(category);
  const independent = likely ? (await reviewPhoto(shapeReview))?.toLowerCase() ?? '' : '';
  const rejectsParcel = /no (?:boiled )?(?:dumplings|jiaozi)|not (?:a )?jiaozi|parcel:\s*(?:neither|wonton|unclear)|no (?:wrapper|parcel)/.test(independent);
  const confirmed = /\bjiaozi\b/.test(independent) && !rejectsParcel && shape.test(independent);
  const hasParcel = confirmed || (!rejectsParcel && evidence.parcel === 'jiaozi' && shape.test(detail));
  const separateSoup = /separate bowl (?:of|contains) (?:a (?:serving of )?)?(?:steaming |hot |small |clear |thick ){0,2}(?:soup|broth)|bowl of (?:soup|broth) (?:sits|is|in)|soup (?:is )?in (?:a|the) separate bowl/.test(independent);
  const hasBroth = separateSoup || ['same_bowl','separate_bowl'].includes(evidence.broth)
    || (confirmed && /in (?:the |a )?same bowl|floating in (?:a |the )?broth/.test(independent));
  if (hasParcel && (hasBroth || parcel.test(category))) {
    const broth = /酸辣/.test(category) ? '酸辣湯' : '湯品';
    category = hasBroth ? '水餃配'+broth : '水餃';
    ingredients = ['水餃', ...(hasBroth ? [broth === '湯品' ? '高湯' : broth] : []),
      ...ingredients.filter(label => !parcel.test(label) && label !== broth)];
    if (hasBroth) {
      const confirmedPlate = confirmed && separateSoup && evidence.parcel === 'jiaozi';
      if (confirmedPlate && unverifiedCut && !/chicken|duck|poultry|bone|wing|leg|meat/.test(independent))
        ingredients = ingredients.filter(item => !/^(?:帶骨禽肉|禽肉)$/.test(item));
      // A separate plate can hide the soup from the initial pass. Restore
      // visible tofu only when the shape description and patch votes agree.
      const withTofu = /(?:contains|with|including) [^.!?\n]{0,80}\btofu\b/.test(independent)
        && !/\b(?:no|not|without|unclear|possibly)\b[^.\n]*\btofu\b/.test(independent);
      if (confirmedPlate && withTofu && !ingredients.some(label => /豆腐|豆製品/.test(label))
          && grid?.filter(h => h.stats?.[68]?.score >= .40 && h.stats[68].area >= 3).length >= 2)
        ingredients.push('豆腐');
      const valid = grams => Number.isInteger(grams) && grams > 0 && grams <= 3000;
      const grams = valid(evidence.totalGrams) ? evidence.totalGrams : (await reviewPhoto(portionReview))?.grams;
      estimatedWeightG = valid(grams) ? grams : null;
    }
  }
  const eggTexture = /egg.{0,12}(?:ribbon|strand|curd)|(?:ribbon|strand).{0,12}egg/;
  if (hasBroth && !ingredients.some(label => /蛋/.test(label)) &&
      ((evidence.visibleEgg === 'ribbons' && eggTexture.test(detail+' '+independent)) ||
       (eggTexture.test(independent) && /contents are|contains|with egg/.test(independent) && !/no (?:visible )?egg/.test(independent))))
    ingredients = [...ingredients, '蛋花'];
  if (closeup && confirmed && separateSoup && hasBroth && ingredients.includes('高湯') && !/酸辣|味噌|貢丸|紫菜/.test(category)) {
    const bowl = require('./foodnet-bowl-review.cjs');
    const box = bowl.locateBowl(grid);
    if (box) {
      const cut = await closeup(box);
      if (cut) {
        const [detail, local] = await Promise.all([reviewPhoto(bowl.detail,cut),inspectCrop?.(cut)]);
        ingredients=bowl.applyBowl(detail,ingredients,grid,local);
        const specific=ingredients.find(x=>x==='酸辣湯'||x==='蛋花湯');
        if(specific) category=category.replace(/湯品$/, specific);
      }
    }
  }
  return { ...prediction, category, ingredients: [...new Set(ingredients)].slice(0,16), estimatedWeightG };
}
module.exports = { reviewSoup };
